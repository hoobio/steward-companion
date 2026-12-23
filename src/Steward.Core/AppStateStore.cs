using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using Steward.Core.Diagnostics;

namespace Steward.Core;

public sealed class AppStateStore : IDisposable
{
    private readonly IReadOnlyList<string> _addonIds;
    private readonly string _path;
    private readonly ILogger? _logger;

    public AppStateStore(IReadOnlyList<string> addonIds, string? path = null, ILogger<AppStateStore>? logger = null)
    {
        _addonIds = addonIds;
        _path = path ?? Path.Combine(LocalData.Folder, "state.json");
        _logger = logger;
        _files = [CharacterSyncPath, ProviderAddonsPath, JourneyUploadsPath, _path];
        _written = new (byte[]?, FileStamp)[_files.Length];
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    public static string Key(string flavourPath, string addonId) => $"{flavourPath}|{addonId}";

    public static string CharacterSyncKey(string guildId, string flavourPath) => $"{guildId}|{flavourPath}";

    public static AutoUpdateMode ParseAutoUpdate(string? value) => value switch
    {
        "always" => AutoUpdateMode.Always,
        "never" => AutoUpdateMode.Never,
        _ => AutoUpdateMode.OutOfGame,
    };

    private string CharacterSyncPath => Path.Combine(Path.GetDirectoryName(_path)!, "character_sync.json");

    private string ProviderAddonsPath => Path.Combine(Path.GetDirectoryName(_path)!, "provider_addons.json");

    private string JourneyUploadsPath => Path.Combine(Path.GetDirectoryName(_path)!, "journey_uploads.json");

    private const int FlushAttempts = 20;
    private const int LoadAttempts = 5;
    private static readonly TimeSpan FlushTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan FlushPoll = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan LastRetryDelay = TimeSpan.FromSeconds(5);

    internal static bool FlushesOnSaveByDefault { get; set; }

    internal bool FlushesOnSave { get; set; } = FlushesOnSaveByDefault;

    private readonly Lock _cacheLock = new();
    private AppState? _cached;

    // Taken after _cacheLock and never held during disk access, so a stalled write blocks neither Load nor Save.
    private readonly object _writeLock = new();
    private readonly object _retrySignal = new();
    private readonly string[] _files;
    private readonly (byte[]? Hash, FileStamp Stamp)[] _written;
    private byte[][]? _pending;
    private FileStamp[] _diskStamps = [];
    private bool _writing;
    private int _failures;

    private readonly record struct FileStamp(DateTime LastWriteUtc, long Length);

    public AppState Load()
    {
        lock (_cacheLock)
        {
            if (!HasPendingWrite)
            {
                ReloadIfChanged();
            }

            return Normalise(_cached!, resolveFolders: false);
        }
    }

    private bool HasPendingWrite
    {
        get
        {
            lock (_writeLock)
            {
                return _pending is not null;
            }
        }
    }

    private void SetDiskStamps(FileStamp[] stamps)
    {
        lock (_writeLock)
        {
            _diskStamps = stamps;
        }
    }

    private FileStamp[] ReadStamps() => [.. _files.Select(Stamp)];

    private void ReloadIfChanged()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var stamps = ReadStamps();
                if (_cached is null || !stamps.AsSpan().SequenceEqual(_diskStamps))
                {
                    _cached = Normalise(WithJourneyUploads(WithProviderAddons(WithCharacterSync(LoadState()))));
                    SetDiskStamps(stamps);
                }

                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && (_cached is not null || attempt < LoadAttempts))
            {
                if (_cached is not null)
                {
                    _logger?.Warn(ex, $"Could not reread {_path}, keeping the state in memory");
                    return;
                }

                Thread.Sleep(FirstRetryDelay);
            }
        }
    }

    private static FileStamp Stamp(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? new FileStamp(file.LastWriteTimeUtc, file.Length) : default;
    }

    private AppState LoadState()
    {
        if (!File.Exists(_path))
        {
            return Normalise(new AppState([], []));
        }

        try
        {
            var state = JsonSerializer.Deserialize(File.ReadAllText(_path), CompanionJsonContext.Default.AppState)
                ?? new AppState([], []);
            return MigrateDevelopChannel(SeedLegacyChannel(Normalise(state), _addonIds));
        }
        catch (JsonException)
        {
            return Normalise(new AppState([], []));
        }
    }

    private AppState WithCharacterSync(AppState state)
    {
        if (!File.Exists(CharacterSyncPath))
        {
            return state;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(CharacterSyncPath), CompanionJsonContext.Default.CharacterSyncState) is { } sync
                ? state with { CharacterSync = sync.CharacterSync, CharacterSyncBatches = sync.CharacterSyncBatches }
                : state;
        }
        catch (JsonException)
        {
            return state;
        }
    }

    private AppState WithProviderAddons(AppState state)
    {
        if (!File.Exists(ProviderAddonsPath))
        {
            return state;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(ProviderAddonsPath), CompanionJsonContext.Default.ProviderAddonsState) is { } providers
                ? state with { ProviderAddons = providers.ProviderAddons }
                : state;
        }
        catch (JsonException)
        {
            return state;
        }
    }

    private AppState WithJourneyUploads(AppState state)
    {
        if (!File.Exists(JourneyUploadsPath))
        {
            return state;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(JourneyUploadsPath), CompanionJsonContext.Default.JourneyUploadsState) is { } uploads
                ? state with { JourneyUploads = uploads.JourneyUploads }
                : state;
        }
        catch (JsonException)
        {
            return state;
        }
    }

    public static AppState RemoveInstall(AppState state, string flavourPath)
    {
        ArgumentNullException.ThrowIfNull(state);

        var prefix = Key(flavourPath, string.Empty);
        return state with
        {
            AddedInstalls = [.. state.AddedInstalls.Where(p => !string.Equals(p, flavourPath, StringComparison.OrdinalIgnoreCase))],
            Installs = state.Installs
                .Where(entry => !entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value),
            RestedXpGuides = (state.RestedXpGuides ?? [])
                .Where(entry => !entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            RestedXpGuideChoices = (state.RestedXpGuideChoices ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            RestedXpGuidesGeneration = (state.RestedXpGuidesGeneration ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            GuildRosterSync = (state.GuildRosterSync ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            PersonAvatars = (state.PersonAvatars ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            CharacterSync = (state.CharacterSync ?? [])
                .Where(entry => !entry.Key.EndsWith("|" + flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            CharacterSyncBatches = (state.CharacterSyncBatches ?? [])
                .Where(entry => !entry.Key.EndsWith("|" + flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            InstallLabels = (state.InstallLabels ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            InstallProducts = (state.InstallProducts ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            IgnoredAddons = (state.IgnoredAddons ?? [])
                .Where(entry => !entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            KeptLocalAddons = (state.KeptLocalAddons ?? [])
                .Where(entry => !entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            OfferedSubAddons = (state.OfferedSubAddons ?? [])
                .Where(entry => !entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            DeclinedRetiredAddons = (state.DeclinedRetiredAddons ?? [])
                .Where(entry => !entry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            ProviderAddons = (state.ProviderAddons ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            MissingSince = (state.MissingSince ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            LostAccess = (state.LostAccess ?? [])
                .Where(entry => !entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            RestedXpForcedGuides = (state.RestedXpForcedGuides ?? [])
                .Where(entry => !string.Equals(entry.Key, flavourPath, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase),
            SelectedInstall = string.Equals(state.SelectedInstall, flavourPath, StringComparison.OrdinalIgnoreCase)
                ? null
                : state.SelectedInstall,
        };
    }

    private static AppState Normalise(AppState state, bool resolveFolders = true) => state with
    {
        Channels = new Dictionary<string, string>(state.Channels ?? [], StringComparer.OrdinalIgnoreCase),
        Installs = new Dictionary<string, InstalledAddonRecord>(state.Installs ?? [], StringComparer.OrdinalIgnoreCase),
        AddedInstalls = [.. state.AddedInstalls ?? []],
        HiddenAddons = [.. state.HiddenAddons ?? []],
        RestedXpGuides = new Dictionary<string, RestedXpGuideRecord>(state.RestedXpGuides ?? [], StringComparer.OrdinalIgnoreCase),
        RestedXpGuideChoices = MergeGuideChoices(state),
        RestedXpForcedGuides = (state.RestedXpForcedGuides ?? []).ToDictionary(
            entry => entry.Key, entry => entry.Value?.ToList()!, StringComparer.OrdinalIgnoreCase),
        RestedXpGuidesGeneration = new Dictionary<string, long>(state.RestedXpGuidesGeneration ?? [], StringComparer.OrdinalIgnoreCase),
        GuildRosterSync = new Dictionary<string, string>(state.GuildRosterSync ?? [], StringComparer.OrdinalIgnoreCase),
        PersonAvatars = (state.PersonAvatars ?? []).ToDictionary(
            entry => entry.Key, entry => entry.Value is null ? null! : new Dictionary<string, string>(entry.Value, entry.Value.Comparer), StringComparer.OrdinalIgnoreCase),
        CharacterSync = new Dictionary<string, CharacterPushRecord>(state.CharacterSync ?? [], StringComparer.OrdinalIgnoreCase),
        CharacterSyncBatches = new Dictionary<string, CharacterSyncBatch>(state.CharacterSyncBatches ?? [], StringComparer.OrdinalIgnoreCase),
        InstallLabels = (state.InstallLabels ?? [])
            .Select(entry => (entry.Key, Label: InstallNames.Clean(entry.Value)))
            .Where(entry => entry.Label is not null)
            .ToDictionary(entry => entry.Key, entry => entry.Label!, StringComparer.OrdinalIgnoreCase),
        InstallProducts = new Dictionary<string, string>(state.InstallProducts ?? [], StringComparer.OrdinalIgnoreCase),
        IgnoredAddons = [.. state.IgnoredAddons ?? []],
        KeptLocalAddons = [.. state.KeptLocalAddons ?? []],
        OfferedSubAddons = [.. state.OfferedSubAddons ?? []],
        DeclinedRetiredAddons = [.. state.DeclinedRetiredAddons ?? []],
        LegacyRestedXpGuideChoice = null,
        DismissedBanners = new Dictionary<string, int>(state.DismissedBanners ?? [], StringComparer.Ordinal),
        ProviderAddons = (state.ProviderAddons ?? []).ToDictionary(
            entry => entry.Key,
            entry => resolveFolders
                ? entry.Value.Select(record => CurseForgeAddons.WithPrimaryFolder(
                    record, folder => LocalAddons.IsAddon(Path.Combine(entry.Key, "Interface", "AddOns"), folder))).ToList()
                : [.. entry.Value],
            StringComparer.OrdinalIgnoreCase),
        MissingSince = new Dictionary<string, DateTimeOffset>(state.MissingSince ?? [], StringComparer.OrdinalIgnoreCase),
        JourneyUploads = new Dictionary<string, JourneyUploadRecord>(state.JourneyUploads ?? [], StringComparer.OrdinalIgnoreCase),
        AddonCatalogue = state.AddonCatalogue is null ? null : [.. state.AddonCatalogue],
        LostAccess = new Dictionary<string, LostAccessAddon>(state.LostAccess ?? [], StringComparer.OrdinalIgnoreCase),
    };

    public static bool IsExcludedFromUpdates(AppState state, string flavourPath, string addonId) =>
        (state.HiddenAddons ?? []).Any(id => string.Equals(id, addonId, StringComparison.OrdinalIgnoreCase))
        || (state.IgnoredAddons ?? []).Any(key => string.Equals(key, Key(flavourPath, addonId), StringComparison.OrdinalIgnoreCase));

    private static Dictionary<string, List<string>> MergeGuideChoices(AppState state)
    {
        var choices = (state.RestedXpGuideChoices ?? []).ToDictionary(
            entry => entry.Key, entry => entry.Value?.ToList()!, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in state.LegacyRestedXpGuideChoice ?? [])
        {
            choices.TryAdd(entry.Key, [entry.Value]);
        }

        return choices;
    }

    internal static AppState SeedLegacyChannel(AppState state, IReadOnlyList<string> addonIds)
    {
        if (state.LegacyChannel is null)
        {
            return state;
        }

        var channels = new Dictionary<string, string>(state.Channels, StringComparer.OrdinalIgnoreCase);
        foreach (var addonId in addonIds)
        {
            channels.TryAdd(addonId, state.LegacyChannel);
        }

        return state with { Channels = channels, LegacyChannel = null };
    }

    internal static AppState MigrateDevelopChannel(AppState state)
    {
        if (!state.Channels.Values.Any(IsRemovedDevelopChannel))
        {
            return state;
        }

        var channels = new Dictionary<string, string>(state.Channels, StringComparer.OrdinalIgnoreCase);
        foreach (var addonId in channels.Keys.ToList())
        {
            if (IsRemovedDevelopChannel(channels[addonId]))
            {
                channels[addonId] = "pre-release";
            }
        }

        return state with { Channels = channels };
    }

    private static bool IsRemovedDevelopChannel(string channel) =>
        string.Equals(channel, "develop", StringComparison.OrdinalIgnoreCase)
        || string.Equals(channel, "development", StringComparison.OrdinalIgnoreCase);

    public bool IsReadOnly { get; set; }

    public void Save(AppState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        lock (_cacheLock)
        {
            var cached = MigrateDevelopChannel(SeedLegacyChannel(Normalise(state, resolveFolders: false), _addonIds));
            if (IsReadOnly)
            {
                _cached = cached;
                if (!HasPendingWrite)
                {
                    SetDiskStamps(ReadStamps());
                }

                return;
            }

            var contents = Serialise(state);
            _cached = cached;
            lock (_writeLock)
            {
                _pending = contents;
                if (!_writing)
                {
                    _writing = true;
                    new Thread(WritePending) { IsBackground = true, Name = "State writer" }.Start();
                }
            }
        }

        if (FlushesOnSave)
        {
            Flush();
        }
    }

    public void Update(Func<AppState, AppState> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_cacheLock)
        {
            Save(change(Load()));
        }
    }

    public void Flush() => Flush(FlushTimeout);

    public void Flush(TimeSpan timeout)
    {
        var started = Stopwatch.StartNew();
        lock (_writeLock)
        {
            var failures = _failures;
            while (_pending is not null && _failures - failures < FlushAttempts && started.Elapsed < timeout)
            {
                lock (_retrySignal)
                {
                    Monitor.PulseAll(_retrySignal);
                }

                Monitor.Wait(_writeLock, FlushPoll);
            }
        }
    }

    public void Dispose()
    {
        FlushesOnSave = true;
        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        Flush();
    }

    private void OnProcessExit(object? sender, EventArgs e) => Flush();

    private static byte[][] Serialise(AppState state) =>
    [
        // Kept out of state.json: an older build sharing that file rewrites it without the keys it does not know.
        JsonSerializer.SerializeToUtf8Bytes(
            new CharacterSyncState(state.CharacterSync ?? [], state.CharacterSyncBatches ?? []),
            CompanionJsonContext.Default.CharacterSyncState),
        JsonSerializer.SerializeToUtf8Bytes(
            new ProviderAddonsState(state.ProviderAddons ?? []),
            CompanionJsonContext.Default.ProviderAddonsState),
        JsonSerializer.SerializeToUtf8Bytes(
            new JourneyUploadsState(state.JourneyUploads ?? []),
            CompanionJsonContext.Default.JourneyUploadsState),
        JsonSerializer.SerializeToUtf8Bytes(
            state with { CharacterSync = null!, CharacterSyncBatches = null!, ProviderAddons = null!, JourneyUploads = null! },
            CompanionJsonContext.Default.AppState),
    ];

    private void WritePending()
    {
        byte[][]? failed = null;
        var delay = FirstRetryDelay;
        while (true)
        {
            byte[][] contents;
            lock (_writeLock)
            {
                contents = _pending!;
            }

            try
            {
                WriteChanged(contents);
            }
            catch (Exception ex)
            {
                if (!ReferenceEquals(failed, contents))
                {
                    _logger?.Warn(ex, $"Could not write every state file beside {_path}, retrying");
                    failed = contents;
                    delay = FirstRetryDelay;
                }

                lock (_writeLock)
                {
                    _failures++;
                }

                lock (_retrySignal)
                {
                    Monitor.Wait(_retrySignal, delay);
                }

                delay = delay * 2 < LastRetryDelay ? delay * 2 : LastRetryDelay;
                continue;
            }

            lock (_writeLock)
            {
                if (ReferenceEquals(_pending, contents))
                {
                    _pending = null;
                    _diskStamps = [.. _written.Select(file => file.Stamp)];
                    _writing = false;
                    Monitor.PulseAll(_writeLock);
                    return;
                }
            }
        }
    }

    private void WriteChanged(byte[][] contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        Exception? first = null;
        var main = _files.Length - 1;
        var mainMayHoldTheOnlyCopy = false;
        for (var i = 0; i < _files.Length; i++)
        {
            if (i == main && mainMayHoldTheOnlyCopy)
            {
                break;
            }

            try
            {
                WriteIfChanged(i, contents[i]);
            }
            catch (Exception ex)
            {
                first ??= ex;
                // An older build kept the side files' data in state.json, and this process's first write of it drops that.
                mainMayHoldTheOnlyCopy |= i != main && _written[main].Hash is null && File.Exists(_path) && !File.Exists(_files[i]);
            }
        }

        if (first is not null)
        {
            ExceptionDispatchInfo.Throw(first);
        }
    }

    private void WriteIfChanged(int index, byte[] contents)
    {
        var hash = SHA256.HashData(contents);
        if (_written[index].Hash is { } written && written.AsSpan().SequenceEqual(hash) && _written[index].Stamp == Stamp(_files[index]))
        {
            return;
        }

        var temporaryPath = $"{_files[index]}.tmp";
        File.WriteAllBytes(temporaryPath, contents);
        // Taken before the move, which keeps it, so another process's later write still shows as a change.
        var stamp = Stamp(temporaryPath);
        File.Move(temporaryPath, _files[index], overwrite: true);
        _written[index] = (hash, stamp);
    }
}
