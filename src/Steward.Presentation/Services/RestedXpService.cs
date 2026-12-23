using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Steward.Core;
using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Steward.App.Services;

public enum GuideSyncOutcome
{
    UpToDate,
    Stale,
    Downloaded,
    Written,
    NeedsNewerAddon,
    Rejected,
    Unfinished,
    ChangedOnDisk,
    NotInstalled,
}

public sealed record GuideSyncResult(GuideSyncOutcome Outcome, DateTimeOffset UpdatedAt, string? Error = null);

public sealed class RestedXpService : IDisposable
{
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RetryAfterFailure = TimeSpan.FromSeconds(10);

    private readonly RestedXpClient _client;
    private readonly StewardClient _stewardClient;
    private readonly AppStateStore _stateStore;
    private readonly IReadOnlyDictionary<string, string[]> _productPrefixes;
    private readonly string _cacheFolder;
    private readonly Dictionary<string, DateTimeOffset> _lastFailure = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _syncGate = new(1, 1);
    private readonly ILogger<RestedXpService> _logger;

    private string? _accessToken;
    private DateTimeOffset _accessExpiresAt;

    public RestedXpService(
        RestedXpClient client,
        StewardClient stewardClient,
        AppStateStore stateStore,
        IReadOnlyDictionary<string, string[]> productPrefixes,
        string cacheFolder,
        ILogger<RestedXpService> logger)
    {
        _client = client;
        _stewardClient = stewardClient;
        _stateStore = stateStore;
        _productPrefixes = productPrefixes;
        _logger = logger;
        _cacheFolder = cacheFolder;
    }

    public void Dispose() => _syncGate.Dispose();

    public RestedXpSession? Session { get; private set; }

    public IReadOnlyList<string> Products { get; private set; } = [];

    public IReadOnlyDictionary<string, Uri> ProductImages { get; private set; } = new Dictionary<string, Uri>();

    public IReadOnlyDictionary<string, long> Timestamps { get; private set; } = new Dictionary<string, long>();

    public bool HasCatalogue { get; private set; }

    public bool IsSignedIn => Session is not null;

    public string? Username => Session?.Username;

    public string? BattleTag { get; private set; }

    public bool TryRestore()
    {
        var stored = _stateStore.Load().EncryptedRestedXpSession;
        if (stored is null)
        {
            return false;
        }

        try
        {
            var json = Encoding.UTF8.GetString(SecretProtection.Unprotect(Convert.FromBase64String(stored), _logger));
            Session = JsonSerializer.Deserialize(json, CompanionJsonContext.Default.RestedXpSession);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException)
        {
            Session = null;
        }

        if (Session is not null)
        {
            RestoreBattleTag();
            if (!HasSignedInBefore)
            {
                _stateStore.Update(state => state with { RestedXpSignedInBefore = true });
            }
        }

        return Session is not null;
    }

    public bool HasSignedInBefore => _stateStore.Load().RestedXpSignedInBefore;

    public DateTimeOffset? SignedInAt => _stateStore.Load().RestedXpSignedInAt;

    public RestedXpCredentials? SavedCredentials
    {
        get
        {
            if (_stateStore.Load().EncryptedRestedXpCredentials is not { } stored)
            {
                return null;
            }

            try
            {
                var json = Encoding.UTF8.GetString(SecretProtection.Unprotect(Convert.FromBase64String(stored), _logger));
                return JsonSerializer.Deserialize(json, CompanionJsonContext.Default.RestedXpCredentials);
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException)
            {
                return null;
            }
        }
    }

    public void RememberCredentials(RestedXpCredentials? credentials)
    {
        string? encrypted = null;
        if (credentials is not null)
        {
            var json = JsonSerializer.Serialize(credentials, CompanionJsonContext.Default.RestedXpCredentials);
            if (SecretProtection.Protect(Encoding.UTF8.GetBytes(json), _logger) is not { } blob)
            {
                _logger.Info("RestedXP credentials not saved: no secret store is available");
                return;
            }

            encrypted = Convert.ToBase64String(blob);
        }

        _stateStore.Update(state => state with { EncryptedRestedXpCredentials = encrypted });
    }

    private void RestoreBattleTag()
    {
        try
        {
            if (new DirectoryInfo(_cacheFolder).EnumerateFiles("*.json").MaxBy(file => file.LastWriteTimeUtc) is not { } newest)
            {
                return;
            }

            BattleTag = JsonSerializer
                .Deserialize(File.ReadAllText(newest.FullName), CompanionJsonContext.Default.RestedXpCachedGuide)?.BnetTag;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
        }
    }

    public async Task CompleteSignInAsync(
        string accessToken, string refreshToken, long expiresAtMs, string? username, CancellationToken cancellationToken)
    {
        await _stewardClient.PostRestedXpSessionAsync(accessToken, refreshToken, expiresAtMs, cancellationToken).ConfigureAwait(true);
        _accessToken = accessToken;
        _accessExpiresAt = DateTimeOffset.FromUnixTimeMilliseconds(expiresAtMs);
        Store(string.IsNullOrWhiteSpace(username) ? "RestedXP account" : username);
    }

    public void SignOut()
    {
        DeleteRemoteSessionAsync().LogFailures(_logger, "RestedXP session delete");
        ClearLocal();
        _stateStore.Update(state => state with { EncryptedRestedXpCredentials = null, RestedXpSignedInBefore = false, RestedXpSignedInAt = null });
    }

    private async Task DeleteRemoteSessionAsync()
    {
        try
        {
            await _stewardClient.DeleteRestedXpSessionAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or SessionExpiredException or OperationCanceledException)
        {
            _logger.Warn(ex, "RestedXP session delete failed");
        }
    }

    private void ClearLocal()
    {
        Session = null;
        _accessToken = null;
        BattleTag = null;
        Products = [];
        ProductImages = new Dictionary<string, Uri>();
        HasCatalogue = false;
        _lastFailure.Clear();
        _stateStore.Update(state => state with { EncryptedRestedXpSession = null });
    }

    public async Task<string?> AcquireAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (Session is null)
        {
            return null;
        }

        if (_accessToken is { } cached && _accessExpiresAt - DateTimeOffset.UtcNow > RefreshMargin)
        {
            return cached;
        }

        var token = await _stewardClient.GetRestedXpTokenAsync(cancellationToken).ConfigureAwait(true);
        if (token is null)
        {
            _logger.Info("RestedXP session is gone on the server");
            ClearLocal();
            throw new RestedXpSessionExpiredException();
        }

        _accessToken = token.AccessToken;
        _accessExpiresAt = DateTimeOffset.FromUnixTimeSeconds(token.ExpiresAt);
        return _accessToken;
    }

    public async Task LoadCatalogueAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (await AcquireAccessTokenAsync(cancellationToken).ConfigureAwait(true) is not { } accessToken)
            {
                return;
            }

            var products = await _client.GetProductsAsync(accessToken, cancellationToken).ConfigureAwait(true);
            Products = [.. products.Select(p => p.ProductName)];
            ProductImages = products
                .Where(p => Uri.TryCreate(p.ProductImageUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                .DistinctBy(p => p.ProductName, StringComparer.Ordinal)
                .ToDictionary(p => p.ProductName, p => new Uri(p.ProductImageUrl!), StringComparer.Ordinal);
            Timestamps = await _client.GetTimestampsAsync(accessToken, cancellationToken).ConfigureAwait(true);
            HasCatalogue = true;
        }
        catch (RestedXpSessionExpiredException)
        {
            ClearLocal();
            throw;
        }
    }

    public bool IsAllowed(WowInstall install, string productName)
    {
        ArgumentNullException.ThrowIfNull(install);

        return Allows(_productPrefixes, install.ProductCode, productName) || IsForced(install, productName);
    }

    public bool IsForced(WowInstall install, string productName)
    {
        ArgumentNullException.ThrowIfNull(install);

        return !Allows(_productPrefixes, install.ProductCode, productName)
            && _stateStore.Load().RestedXpForcedGuides.GetValueOrDefault(install.FlavourPath)?.Contains(productName, StringComparer.Ordinal) == true;
    }

    public void SetForced(string flavourPath, string productName, bool forced) => _stateStore.Update(state =>
    {
        var products = state.RestedXpForcedGuides.GetValueOrDefault(flavourPath) ?? [];
        products.RemoveAll(product => string.Equals(product, productName, StringComparison.Ordinal));
        if (forced)
        {
            products.Add(productName);
        }

        state.RestedXpForcedGuides[flavourPath] = products;
        return state;
    });

    private static readonly Dictionary<string, string[]> ClientOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RestedXP Trailblazer Classic Era Beta Build"] = ["wowf", "wow_classic_beta"],
    };

    internal static bool Allows(IReadOnlyDictionary<string, string[]> productPrefixes, string? productCode, string productName) =>
        productCode is { } code
        && (ClientOverrides.TryGetValue(productName, out var overrideCodes) && overrideCodes.Contains(code, StringComparer.OrdinalIgnoreCase)
            || AllowsByPrefix(productPrefixes, code, productName));

    private static bool AllowsByPrefix(IReadOnlyDictionary<string, string[]> productPrefixes, string code, string productName) =>
        productPrefixes.TryGetValue(code, out var prefixes)
        && prefixes.Any(prefix => prefix.Length == 0 ? !IsClaimed(productPrefixes, productName) : productName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    // RestedXP names retail guides with no client prefix, so an empty prefix takes every product no other client's prefix claims.
    private static bool IsClaimed(IReadOnlyDictionary<string, string[]> productPrefixes, string productName) => productPrefixes.Values.Any(prefixes =>
        prefixes.Any(prefix => prefix.Length > 0 && productName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));

    public IReadOnlyList<string> GuideChoices(WowInstall install)
    {
        ArgumentNullException.ThrowIfNull(install);

        return _stateStore.Load().RestedXpGuideChoices.GetValueOrDefault(install.FlavourPath) is { } stored
            ? [.. stored.Where(product => Products.Contains(product, StringComparer.Ordinal))]
            : [.. Products.Where(product => IsAllowed(install, product))];
    }

    public void SetGuideChoices(string flavourPath, IReadOnlyList<string> products) => _stateStore.Update(state =>
    {
        state.RestedXpGuideChoices[flavourPath] = [.. products];
        return state;
    });

    public async Task<IReadOnlyDictionary<string, GuideSyncResult>> SyncAsync(
        WowInstall install, IReadOnlyList<string> products, CancellationToken cancellationToken, bool force = false)
    {
        ArgumentNullException.ThrowIfNull(install);
        ArgumentNullException.ThrowIfNull(products);

        await _syncGate.WaitAsync(cancellationToken).ConfigureAwait(true);
        try
        {
            return await SyncCoreAsync(install, products, force, cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            _syncGate.Release();
        }
    }

    private async Task<IReadOnlyDictionary<string, GuideSyncResult>> SyncCoreAsync(
        WowInstall install, IReadOnlyList<string> products, bool force, CancellationToken cancellationToken)
    {
        var results = new Dictionary<string, GuideSyncResult>(StringComparer.Ordinal);
        var strings = new List<(string Name, string Text, string? Tag, long UpdatedAt)>();
        var serverTimestamps = new Dictionary<string, long>(StringComparer.Ordinal);

        var prefix = AppStateStore.Key(install.FlavourPath, string.Empty);
        foreach (var productName in products)
        {
            if (!Timestamps.TryGetValue(productName, out var serverTimestamp))
            {
                results[productName] = new GuideSyncResult(
                    GuideSyncOutcome.Stale, DateTimeOffset.UnixEpoch, $"RestedXP publish no timestamp for {productName}.");
                continue;
            }

            var updatedAt = DateTimeOffset.FromUnixTimeMilliseconds(serverTimestamp);
            var (guide, tag) = await Task.Run(() => ReadCached(productName, serverTimestamp), cancellationToken).ConfigureAwait(true);
            if (guide is null)
            {
                var (downloaded, downloadedTag, error) = await FetchAsync(productName, serverTimestamp, cancellationToken).ConfigureAwait(true);
                if (downloaded is null)
                {
                    results[productName] = new GuideSyncResult(GuideSyncOutcome.Stale, updatedAt, error);
                    continue;
                }

                guide = downloaded;
                tag = downloadedTag;
            }

            serverTimestamps[productName] = serverTimestamp;
            strings.Add((productName, guide, tag, serverTimestamp));
            results[productName] = new GuideSyncResult(GuideSyncOutcome.UpToDate, updatedAt);
        }

        if (strings.Count != products.Count)
        {
            return results;
        }

        var writtenAt = DateTimeOffset.Now;
        long generation;
        StewardGuidesWriteResult writeResult;
        try
        {
            writeResult = await Task.Run(() => StewardGuidesAddon.Write(install.AddOnsPath, strings, writtenAt.ToUnixTimeMilliseconds(), force), CancellationToken.None).ConfigureAwait(true);
            generation = writeResult.Generation;
            var descriptor = writeResult.Outcome switch
            {
                StewardGuidesWriteOutcome.Written => "written",
                StewardGuidesWriteOutcome.ChangedOnDisk => "changed on disk",
                StewardGuidesWriteOutcome.NotInstalled => "not installed",
                _ => "skipped, unchanged",
            };
            _logger.Info($"StewardGuides {descriptor} for {install.FlavourPath}, {strings.Count} product(s)");
            if (writeResult.Outcome is StewardGuidesWriteOutcome.NotInstalled)
            {
                foreach (var (productName, _, _, _) in strings)
                {
                    results[productName] = new GuideSyncResult(
                        GuideSyncOutcome.NotInstalled, DateTimeOffset.FromUnixTimeMilliseconds(serverTimestamps[productName]));
                }

                return results;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _logger.Warn(ex, $"StewardGuides write failed for {install.FlavourPath}");
            foreach (var (productName, _, _, _) in strings)
            {
                results[productName] = new GuideSyncResult(
                    GuideSyncOutcome.Downloaded, DateTimeOffset.FromUnixTimeMilliseconds(serverTimestamps[productName]), ex.Message);
            }

            return results;
        }

        _stateStore.Update(state =>
        {
            foreach (var staleKey in state.RestedXpGuides.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                state.RestedXpGuides.Remove(staleKey);
            }

            state.RestedXpGuidesGeneration[install.FlavourPath] = generation;
            foreach (var (productName, _, _, _) in strings)
            {
                state.RestedXpGuides[AppStateStore.Key(install.FlavourPath, productName)] =
                    new RestedXpGuideRecord(serverTimestamps[productName], writtenAt);
            }

            return state;
        });

        foreach (var (productName, _, _, _) in strings)
        {
            var serverTimestamp = serverTimestamps[productName];
            results[productName] = writeResult.Outcome switch
            {
                StewardGuidesWriteOutcome.Written => new GuideSyncResult(
                    GuideSyncOutcome.Written, DateTimeOffset.FromUnixTimeMilliseconds(serverTimestamp)),
                StewardGuidesWriteOutcome.ChangedOnDisk => new GuideSyncResult(
                    GuideSyncOutcome.ChangedOnDisk, DateTimeOffset.FromUnixTimeMilliseconds(serverTimestamp)),
                _ => results[productName],
            };
        }

        return results;
    }

    public DateTimeOffset? WrittenAt(WowInstall install) =>
        _stateStore.Load().RestedXpGuidesGeneration.TryGetValue(install.FlavourPath, out var generation)
            ? DateTimeOffset.FromUnixTimeMilliseconds(generation)
            : null;

    public IReadOnlyDictionary<string, GuideSyncResult> Confirm(WowInstall install, IReadOnlyList<string> products)
    {
        ArgumentNullException.ThrowIfNull(install);
        ArgumentNullException.ThrowIfNull(products);

        var results = new Dictionary<string, GuideSyncResult>(StringComparer.Ordinal);
        var state = _stateStore.Load();
        if (!state.RestedXpGuidesGeneration.TryGetValue(install.FlavourPath, out var generation))
        {
            return results;
        }

        var current = StewardGuidesSavedVariables.Read(install.FlavourPath)
            .Where(file => file.Generation == generation)
            .ToList();
        var rejected = new Dictionary<string, RestedXpGuideRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var productName in products)
        {
            var key = AppStateStore.Key(install.FlavourPath, productName);
            if (!state.RestedXpGuides.TryGetValue(key, out var record)
                || ReadCached(productName, record.Timestamp).Guide is not { } guide
                || StewardGuidesAddon.Hash(guide) is not { } hash)
            {
                continue;
            }

            var updatedAt = DateTimeOffset.FromUnixTimeMilliseconds(record.Timestamp);
            if (current.Any(file => file.Imported.Contains(hash)))
            {
                results[productName] = new GuideSyncResult(GuideSyncOutcome.UpToDate, updatedAt);
            }
            else if (current.Select(file => file.Status.GetValueOrDefault(hash)).FirstOrDefault(text => text is not null) is { } status)
            {
                results[productName] = new GuideSyncResult(GuideSyncOutcome.Rejected, updatedAt, status);
                rejected[key] = record;
            }
            else if (current.Count > 0)
            {
                results[productName] = new GuideSyncResult(GuideSyncOutcome.Unfinished, updatedAt);
            }
            else
            {
                results[productName] = new GuideSyncResult(GuideSyncOutcome.Written, updatedAt);
            }
        }

        if (rejected.Count > 0)
        {
            _stateStore.Update(latest =>
            {
                foreach (var (key, record) in rejected.Where(entry => latest.RestedXpGuides.GetValueOrDefault(entry.Key) == entry.Value))
                {
                    latest.RestedXpGuides.Remove(key);
                }

                return latest;
            });
        }

        return results;
    }

    private async Task<(string? Guide, string? Tag, string? Error)> FetchAsync(string productName, long timestamp, CancellationToken cancellationToken)
    {
        if (Session is null)
        {
            return (null, null, null);
        }

        if (_lastFailure.TryGetValue(productName, out var failedAt) && DateTimeOffset.UtcNow - failedAt < RetryAfterFailure)
        {
            return (null, null, null);
        }

        try
        {
            if (await AcquireAccessTokenAsync(cancellationToken).ConfigureAwait(true) is not { } accessToken)
            {
                return (null, null, null);
            }

            var downloaded = await _client.DownloadGuideAsync(accessToken, productName, cancellationToken).ConfigureAwait(true);
            if (string.IsNullOrWhiteSpace(downloaded.BnetTag))
            {
                _lastFailure[productName] = DateTimeOffset.UtcNow;
                return (null, null, "RestedXP has no BattleTag on your account, so the guide cannot be bound to you. Add one at account.restedxp.com, then Refresh.");
            }

            await Task.Run(() => Cache(productName, timestamp, downloaded), CancellationToken.None).ConfigureAwait(true);
            return (downloaded.Guide, downloaded.BnetTag, null);
        }
        catch (RestedXpSessionExpiredException)
        {
            ClearLocal();
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or TaskCanceledException or SessionExpiredException)
        {
            _logger.Warn(ex, $"RestedXP guide fetch failed for {productName}");
            _lastFailure[productName] = DateTimeOffset.UtcNow;
            return (null, null, ex.Message);
        }
    }

    private void Store(string username)
    {
        Session = new RestedXpSession(username);
        _stateStore.Update(state => state with { RestedXpSignedInBefore = true, RestedXpSignedInAt = DateTimeOffset.UtcNow });

        var json = JsonSerializer.Serialize(Session, CompanionJsonContext.Default.RestedXpSession);
        if (SecretProtection.Protect(Encoding.UTF8.GetBytes(json), _logger) is not { } blob)
        {
            _logger.Info("RestedXP session kept in memory only: no secret store is available");
            return;
        }

        _stateStore.Update(state => state with { EncryptedRestedXpSession = Convert.ToBase64String(blob) });
    }

    private string CachePath(string productName, string extension)
    {
        var name = string.Join('_', productName.Split(Path.GetInvalidFileNameChars()));
        return Path.Combine(_cacheFolder, name + extension);
    }

    private (string? Guide, string? Tag) ReadCached(string productName, long timestamp)
    {
        try
        {
            var metaPath = CachePath(productName, ".json");
            var guidePath = CachePath(productName, ".txt");
            if (!File.Exists(metaPath) || !File.Exists(guidePath))
            {
                return (null, null);
            }

            var meta = JsonSerializer.Deserialize(File.ReadAllText(metaPath), CompanionJsonContext.Default.RestedXpCachedGuide);
            if (meta?.Timestamp != timestamp)
            {
                return (null, null);
            }

            BattleTag ??= meta.BnetTag;
            return (File.ReadAllText(guidePath), meta.BnetTag);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return (null, null);
        }
    }

    private void Cache(string productName, long timestamp, RestedXpGuide guide)
    {
        Directory.CreateDirectory(_cacheFolder);
        BattleTag = guide.BnetTag ?? BattleTag;
        File.WriteAllText(CachePath(productName, ".txt"), guide.Guide);
        File.WriteAllText(
            CachePath(productName, ".json"),
            JsonSerializer.Serialize(new RestedXpCachedGuide(timestamp, guide.BnetTag), CompanionJsonContext.Default.RestedXpCachedGuide));
    }
}
