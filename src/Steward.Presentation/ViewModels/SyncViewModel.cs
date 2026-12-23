using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Logging;

using Steward.App.Services;
using Steward.Core;

namespace Steward.App.ViewModels;

public sealed partial class SyncViewModel : ObservableObject, IDisposable
{
    private const string ProfessionsDatasetKey = "professions";
    private const string GuildRosterDatasetKey = "guild-roster";
    private const string GuildProfessionsDatasetKey = "guild-professions";
    private const string StewardSyncFileName = "StewardSync.lua";

    private const string GuildlessNote = "Log in to a character in a guild.";
    private const string NoSyncFeatureNote = "Your account can't push characters (missing the sync feature).";
    private const string OutdatedProfessionsNote = "Update the Steward addon: some characters' professions are in an old format and were not sent.";

    private static readonly string[] SummaryNames =
    [
        nameof(HasWaiting),
        nameof(NoInstallVisibility),
        nameof(CardsVisibility),
        nameof(CardVisibility),
        nameof(Current),
        nameof(AddonMissingVisibility),
        nameof(NeverExportedVisibility),
        nameof(NotReleasedVisibility),
        nameof(SubtitleGuild),
        nameof(SubtitleSynced),
        nameof(SubtitleRunningVisibility),
        nameof(GeneratedFilePath),
        nameof(GeneratedFileStatus),
        nameof(GeneratedFileErrorVisibility),
        nameof(ShowsGeneratedFileHairline),
        nameof(ShowsJourneyHairline),
        nameof(JourneyVisibility),
        nameof(SyncNowVisibility),
        nameof(IsProfessionsOnlySync),
    ];

    private readonly MainViewModel _main;
    private readonly SavedVariablesWatcherSet _watchers;
    private readonly Dictionary<string, bool> _expansionChoices = new(StringComparer.OrdinalIgnoreCase);

    private static object? _professionsIcon;
    private static object? _guildProfessionsIcon;
    private static object? _guildRosterIcon;

    private bool _isReloading;
    private bool _reloadAgain;
    private Task _reload = Task.CompletedTask;
    private GeneratedFile _generatedFile = new(null, false);

    private object ProfessionsIcon => _professionsIcon ??= Asset("Professions.png");

    private object GuildProfessionsIcon => _guildProfessionsIcon ??= Asset("GuildProfessions.png");

    private object GuildRosterIcon => _guildRosterIcon ??= Asset("GuildRoster.png");

    private object Asset(string fileName) => _main.Platform.ImageFromAsset(fileName, null);

    public SyncViewModel(MainViewModel main, ILogger logger)
    {
        _main = main;
        _watchers = new SavedVariablesWatcherSet(
            $"{StewardSavedVariables.AddonName}.lua",
            _ => _main.SavedVariablesWrittenAsync().LogFailures(logger, "Pushing saved variables"),
            main.Platform,
            logger);
        _main.CharacterSyncRows.CollectionChanged += (_, _) =>
        {
            SyncCharacterPushRows();
            Recompute();
        };
        _main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.CanPushCharacters))
            {
                SyncCharacterPushRows();
                Recompute();
            }
            else if (e.PropertyName == nameof(MainViewModel.JourneyRowVisibility))
            {
                Recompute();
            }
            else if (e.PropertyName == nameof(MainViewModel.SelectedInstall))
            {
                ReloadAsync().LogFailures(logger, "Reloading saved variables");
            }
            else if (e.PropertyName == nameof(MainViewModel.SelectedGuild))
            {
                Recompute();
            }
        };
    }

    public void Dispose() => _watchers.Dispose();

    public MainViewModel Main => _main;

    public Action? StateChanged { get; set; }

    public ObservableCollection<SyncInstallViewModel> Installs { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UnreachableIsOpen))]
    public partial bool IsUnreachable { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GeneratedFileErrorVisibility))]
    public partial string? GeneratedFileError { get; set; }

    public bool IsProfessionsOnlySync => _main.IsProfessionsOnlySync;


    public bool HasWaiting => _main.CanPushCharacters && Installs.Any(install =>
        install.ExportState == SyncExportState.Ready
        && install.Datasets.FirstOrDefault(dataset => dataset.Key == ProfessionsDatasetKey) is { } pushRow
        && (pushRow.CharacterSync is null || pushRow.CharacterSync.Error is not null));

    public bool NoInstallVisibility => _main.Installs.Count == 0;

    public bool CardsVisibility =>
        !NoInstallVisibility
        && !AddonMissingVisibility
        && !NeverExportedVisibility
        && !NotReleasedVisibility;

    public bool NotReleasedVisibility =>
        Installs.Count > 0 && ForeverLaunch.HasNoCharacters(_main.SelectedInstall?.Install.ProductCode, DateTimeOffset.Now);

    public static string NotReleasedText => "Your characters show here once you play it.";

    public bool AddonMissingVisibility =>
        Installs.Count > 0 && Installs.All(install => install.AddonMissing) && !NotReleasedVisibility;

    public bool NeverExportedVisibility =>
        Installs.Count > 0
        && !Installs.All(install => install.AddonMissing)
        && Installs.All(install => install.ReadError is null && install.ExportState == SyncExportState.NoFile)
        && !NotReleasedVisibility;

    public bool CardVisibility => _main.Installs.Count > 0;

    public SyncInstallViewModel? Current => Installs.FirstOrDefault();

    public string SubtitleGuild => _main.SelectedGuild?.Label ?? "";

    public string SubtitleSynced
    {
        get
        {
            var latest = _main.CharacterSyncRows.Max(row => row.PushedAt);
            return latest is null ? ""
                : SubtitleGuild.Length > 0 ? $" · last synced {Relative(latest)}"
                : $"Last synced {Relative(latest)}";
        }
    }

    public bool SubtitleRunningVisibility => _main.SelectedInstall?.Client is not null && _generatedFile.AwaitsReload;

    public string GeneratedFilePath => _main.SelectedInstall is { } install
        ? StewardSyncFile.PathFor(install.AddOnsPath)
        : "";

    public string GeneratedFileStatus => _generatedFile.WrittenUtc is { } written
        ? $" · written {Relative(written.ToLocalTime())}"
        : " · not written yet, readable in game after /reload";

    public bool GeneratedFileErrorVisibility => GeneratedFileError is not null;

    public bool ShowsJourneyHairline => CardsVisibility;

    public bool ShowsGeneratedFileHairline => CardsVisibility || JourneyVisibility;

    public bool JourneyVisibility => _main.JourneyRowVisibility && !NotReleasedVisibility;

    public bool UnreachableIsOpen => IsUnreachable;

    public bool SyncNowVisibility => _main.CanPushCharacters;

    public Task ReloadAsync()
    {
        if (_isReloading)
        {
            _reloadAgain = true;
            return _reload;
        }

        _isReloading = true;
        return _reload = ReloadUntilCurrentAsync();
    }

    private async Task ReloadUntilCurrentAsync()
    {
        try
        {
            SyncInstallFiles? files;
            WowInstallViewModel? install;
            do
            {
                _reloadAgain = false;
                IsUnreachable = !_main.IsApiReachable;
                _watchers.Sync(_main.Installs.Select(watched => watched.FlavourPath));
                install = _main.SelectedInstall is { } selected && _main.Installs.Contains(selected) ? selected : null;
                var (read, client) = (install?.Install, install?.Client);
                files = read is null ? null : await Task.Run(() => ReadFiles(read, client)).ConfigureAwait(true);
            }
            while (_reloadAgain);

            _generatedFile = files?.Generated ?? new GeneratedFile(null, false);
            IReadOnlyList<SyncInstallViewModel> fresh = install is null || files is null ? [] : [Build(install, files)];
            if (fresh.Select(view => view.Shape).SequenceEqual(Installs.Select(view => view.Shape)))
            {
                for (var i = 0; i < fresh.Count; i++)
                {
                    Installs[i].CopyFrom(fresh[i]);
                }
            }
            else
            {
                Installs.Clear();
                foreach (var view in fresh)
                {
                    Installs.Add(view);
                }
            }

            SyncCharacterPushRows();
            Recompute();
        }
        finally
        {
            _isReloading = false;
        }
    }

    private sealed record SyncInstallFiles(bool AddonMissing, SavedVariablesSnapshot? Snapshot, string? ReadError, bool IsGuildDataWritten, GeneratedFile Generated);

    private sealed record GeneratedFile(DateTime? WrittenUtc, bool AwaitsReload);

    private SyncInstallFiles ReadFiles(WowInstall install, WowClientProcess? client)
    {
        SavedVariablesSnapshot? snapshot = null;
        string? readError = null;
        try
        {
            snapshot = MainViewModel.ReadStewardSavedVariables(install.FlavourPath, install.ProductCode);
        }
        catch (FormatException ex)
        {
            readError = ex.Message;
        }

        return new SyncInstallFiles(
            !LocalAddons.IsAddon(install.AddOnsPath, StewardSavedVariables.AddonName),
            snapshot,
            readError,
            _main.IsGuildDataWritten(install.FlavourPath, install.AddOnsPath),
            ReadGeneratedFile(install, client));
    }

    private static GeneratedFile ReadGeneratedFile(WowInstall install, WowClientProcess? client)
    {
        DateTime? written = new FileInfo(StewardSyncFile.PathFor(install.AddOnsPath)) is { Exists: true } file ? file.LastWriteTimeUtc : null;
        return new GeneratedFile(written, SavedVariablesFreshness.AwaitsReload(install.FlavourPath, written, client));
    }

    private void SyncCharacterPushRows()
    {
        foreach (var install in Installs)
        {
            var pushRow = install.Datasets.FirstOrDefault(dataset => dataset.Key == ProfessionsDatasetKey);
            if (pushRow is null)
            {
                continue;
            }

            if (install.ExportState == SyncExportState.Guildless)
            {
                pushRow.CharacterSync = null;
                pushRow.Note = GuildlessNote;
                continue;
            }

            pushRow.CharacterSync = _main.CanPushCharacters
                ? _main.CharacterSyncRows.FirstOrDefault(row => row.FlavourPath == install.FlavourPath)
                : null;
            pushRow.Note = pushRow.CharacterSync is null
                ? NoSyncFeatureNote
                : install.OutdatedProfessions > 0 ? OutdatedProfessionsNote : null;
        }
    }

    public async Task WriteGeneratedFileAsync(WowInstall? installed = null)
    {
        GeneratedFileError = await (installed is null ? _main.SyncFileAsync() : _main.RestoreSyncFileAfterInstallAsync(installed)).ConfigureAwait(true);
        if (_main.SelectedInstall is { Install: var install, Client: var client } selected)
        {
            var generated = await Task.Run(() => ReadGeneratedFile(install, client)).ConfigureAwait(true);
            if (_main.SelectedInstall == selected)
            {
                _generatedFile = generated;
            }
        }

        Recompute();
    }

    private SyncInstallViewModel Build(WowInstallViewModel install, SyncInstallFiles files)
    {
        var snapshot = files.Snapshot;
        var isStale = SavedVariablesFreshness.Judge(snapshot, install.Client) == Freshness.Stale;
        var exportedAt = Relative(SavedVariablesFreshness.LastWrite(snapshot));
        var sourceFile = SourceFile(snapshot);

        var view = new SyncInstallViewModel
        {
            DisplayName = install.Label,
            FlavourPath = install.FlavourPath,
            ClientVersion = install.ClientVersion,
            IsClientRunning = install.IsClientRunning,
            AddonMissing = files.AddonMissing,
            ExportState = snapshot?.ExportState ?? SyncExportState.NoFile,
            ReadError = files.ReadError,
            OutdatedProfessions = snapshot?.OutdatedProfessions ?? 0,
        };

        IReadOnlyList<CharacterPushRoute> routes = snapshot is null ? [] : _main.CharacterRoutes(snapshot);
        var routed = routes.SelectMany(route =>
        {
            var outcomes = _main.GetCharacterOutcomes(route.GuildId, install.FlavourPath);
            var batchCurrent = !route.ProfessionsOnly && _main.IsCharacterPushCurrent(route.GuildId, install.FlavourPath, route.Scope.Fingerprint);
            return route.Scope.Characters.Select(c =>
            {
                var outcome = outcomes.GetValueOrDefault(c.CharacterGuid);
                var fingerprint = route.ProfessionsOnly ? CharacterSyncMapping.ProfessionsFingerprint(snapshot!.Professions.GetValueOrDefault(c.CharacterGuid),snapshot.Gear.GetValueOrDefault(c.CharacterGuid), snapshot.Forwarded.GetValueOrDefault(c.CharacterGuid)) : null;
                return (Route: route, Observation: c, Outcome: outcome, State: CharacterPushRouting.StateOf(outcome, route.ProfessionsOnly, fingerprint, batchCurrent));
            });
        }).ToList();
        var coveredCharacters = routed
            .GroupBy(r => r.Observation.CharacterGuid, StringComparer.Ordinal)
            .Select(group => (
                Observation: group.First().Observation,
                ProfessionsOnly: group.Any(r => r.Route.ProfessionsOnly),
                State: CharacterPushRouting.Combine(group.Select(r => r.State)),
                Rejection: group
                    .Where(r => r.State == ProfessionsCharacterState.Rejected)
                    .Select(r => (r.Route.GuildId, r.Outcome?.Reason))
                    .FirstOrDefault()))
            .Where(c => c.State is not null)
            .Select(c => (
                c.Observation,
                c.ProfessionsOnly,
                c.Rejection.Reason,
                View: Character(c.Observation, snapshot!.Professions, c.State!.Value, c.Rejection.GuildId, c.Rejection.Reason)))
            .ToList();
        var servers = routed.Where(r => r.State is not null).Select(r => r.Route.GuildId).Distinct(StringComparer.Ordinal).Count();
        var rosterCharacters = _main.LastDirectory?.Characters;
        var myUserId = _main.UserId;
        var shown = coveredCharacters
            .Where(c => c.ProfessionsOnly || CharacterSyncMapping.IsOwnCharacter(c.Observation, rosterCharacters, myUserId))
            .ToList();
        foreach (var character in shown
            .Select(c => c.View)
            .OrderBy(c => c.State)
            .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            view.ProfessionsCharacters.Add(character);
        }

        var synced = coveredCharacters.Count(c => c.View.State == ProfessionsCharacterState.Synced);
        var pending = coveredCharacters.Count(c => c.View.State == ProfessionsCharacterState.Pending);
        var rejected = coveredCharacters.Count(c => c.View.State == ProfessionsCharacterState.Rejected);
        var notLinked = coveredCharacters.Count(c => c.View.State == ProfessionsCharacterState.Rejected && c.Reason == CharacterSyncRejectionCopy.NotLinkedReason);
        view.HasNoOwnCharacters = coveredCharacters.Count > 0 && shown.Count == 0;
        var serversText = $"{servers} server{(servers == 1 ? "" : "s")}";
        var professions = Dataset(
            ProfessionsDatasetKey,
            "Your characters",
            coveredCharacters.Count == 0 ? "characters"
                : $"character{(coveredCharacters.Count == 1 ? "" : "s")} {(pending == 0 ? $"synced to {serversText}" : $"for {serversText}, sending shortly")}",
            coveredCharacters.Count,
            sourceFile,
            exportedAt,
            isStale,
            isFirst: true,
            isSynced: synced > 0 && pending == 0);
        professions.IconSource = ProfessionsIcon;
        professions.StatusText = coveredCharacters.Count == 0 && snapshot is { HasAccountData: true, Characters.Count: > 0 }
            ? "No characters on a server's guild list"
            : ProfessionsStatus(synced, pending, notLinked, rejected - notLinked);
        view.Datasets.Add(professions);
        view.ProfessionsDataset = professions;
        view.ApplyExpansion(_expansionChoices.GetValueOrDefault(install.FlavourPath));
        view.ExpansionChosen = (flavourPath, expanded) => _expansionChoices[flavourPath] = expanded;

        var written = files.IsGuildDataWritten;
        var directory = _main.LastDirectory;
        var officerDirectory = _main.HasStewardFeature ? directory : null;
        if (_main.HasRosterFeature || _main.HasStewardFeature)
        {
            var guildRoster = Dataset(
                GuildRosterDatasetKey,
                "Guild roster",
                $"people, {directory?.Characters?.Count ?? 0} characters",
                directory?.People?.Count ?? officerDirectory?.Members ?? 0,
                StewardSyncFileName,
                "",
                false,
                isFirst: true);
            guildRoster.IconSource = GuildRosterIcon;
            AddPullDataset(view, guildRoster, directory?.People is not null || officerDirectory is not null, written);
        }

        if (_main.HasProfessionsFeature || _main.HasStewardFeature)
        {
            var guildProfessions = Dataset(
                GuildProfessionsDatasetKey,
                "Guild professions",
                $"characters, {directory?.Catalogue ?? 0} professions",
                directory?.Professions ?? 0,
                StewardSyncFileName,
                "",
                false,
                isFirst: view.PullDatasets.Count == 0);
            guildProfessions.IconSource = GuildProfessionsIcon;
            AddPullDataset(view, guildProfessions, directory?.Professions is not null || officerDirectory?.Catalogue > 0, written);
        }

        return view;
    }

    private ProfessionsCharacterViewModel Character(
        CharacterObservation character,
        IReadOnlyDictionary<string, CharacterProfessions> professions,
        ProfessionsCharacterState state,
        string? rejectingGuildId,
        string? rejection) => new(
            character.Name,
            character.Level,
            WowClasses.NameFor(character.ClassId),
            ProfessionsSkillSummary.Format(professions.GetValueOrDefault(character.CharacterGuid)?.Skills),
            state,
            state == ProfessionsCharacterState.Rejected && rejectingGuildId is not null && rejection is not null
                ? _main.DescribeRejection(rejectingGuildId, character.CharacterGuid, rejection)
                : null);

    private static void AddPullDataset(SyncInstallViewModel view, SyncDatasetViewModel dataset, bool pulled, bool written)
    {
        dataset.IsSynced = pulled && written;
        dataset.StatusText = !pulled ? "Not pulled yet" : written ? "In game after /reload" : "Not written to the game yet";
        view.Datasets.Add(dataset);
        view.PullDatasets.Add(dataset);
    }

    private static string? ProfessionsStatus(int synced, int pending, int notLinked, int otherRejected)
    {
        if (pending == 0 && notLinked == 0 && otherRejected == 0)
        {
            return synced == 0 ? null : "In sync with the guild";
        }

        string?[] parts =
        [
            synced > 0 ? $"{synced} synced" : null,
            pending > 0 ? $"{Characters(pending)} not sent yet" : null,
            notLinked > 0 ? $"{Characters(notLinked)} linked to other accounts" : null,
            otherRejected > 0 ? $"{Characters(otherRejected)} not accepted" : null,
        ];
        return string.Join(", ", parts.OfType<string>());
    }

    private static string Characters(int count) => $"{count} character{(count == 1 ? "" : "s")}";

    private static SyncDatasetViewModel Dataset(
        string key,
        string name,
        string unit,
        int localCount,
        string sourceFile,
        string exportedAt,
        bool isStale,
        bool isFirst,
        bool isSynced = false) => new()
    {
        Key = key,
        Name = name,
        Unit = unit,
        SourceFile = sourceFile,
        LocalCount = localCount,
        ExportedAtText = exportedAt,
        IsStale = isStale,
        IsFirst = isFirst,
        IsSynced = isSynced,
    };

    private static string SourceFile(SavedVariablesSnapshot? snapshot) => snapshot switch
    {
        null or { Files.Count: 0 } => "no saved variables file",
        { Files.Count: 1 } => Path.GetFileName(snapshot.Files[0].Path),
        _ => $"{snapshot.Files.Count} files",
    };

    internal static string Relative(DateTimeOffset? moment)
    {
        if (moment is null)
        {
            return "never";
        }

        var elapsed = DateTimeOffset.Now - moment.Value;
        return true switch
        {
            _ when elapsed < TimeSpan.FromMinutes(1) => "just now",
            _ when elapsed < TimeSpan.FromHours(1) =>
                $"{(int)elapsed.TotalMinutes} minute{((int)elapsed.TotalMinutes == 1 ? "" : "s")} ago",
            _ when elapsed < TimeSpan.FromDays(1) =>
                $"{(int)elapsed.TotalHours} hour{((int)elapsed.TotalHours == 1 ? "" : "s")} ago",
            _ => $"{(int)elapsed.TotalDays} day{((int)elapsed.TotalDays == 1 ? "" : "s")} ago",
        };
    }

    [RelayCommand]
    private async Task SyncNowAsync()
    {
        await _main.PushCharacterSyncAsync(force: true).ConfigureAwait(true);
        if (!IsProfessionsOnlySync)
        {
            await WriteGeneratedFileAsync().ConfigureAwait(true);
        }

        await ReloadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        // AsyncRelayCommand never reports IsRunning for a task that completes synchronously, which ReloadAsync does with no install selected.
        await Task.Yield();
        await ReloadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task WriteAgainAsync()
    {
        GeneratedFileError = await _main.RewriteGuildDataAsync().ConfigureAwait(true);
        await ReloadAsync().ConfigureAwait(true);
    }

    private void Recompute()
    {
        foreach (var name in SummaryNames)
        {
            OnPropertyChanged(name);
        }

        StateChanged?.Invoke();
    }
}
