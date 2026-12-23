using System.Collections.Concurrent;
using System.Diagnostics;

using Steward.Core;

namespace Steward.App.Services;

public static class ManifestIcon
{
    private const int DisplayPixels = 36;
    private static readonly ConcurrentDictionary<Uri, string> CachePaths = new();
    private static readonly ConcurrentDictionary<Uri, Task<byte[]?>> Refreshes = new();

    public static HttpClient Http { get; set; } = new();

    public static string CacheFolder { get; set; } = Path.Combine(LocalData.Folder, "icons");

    public static object For(IUiPlatform platform, ManagedAddon addon)
    {
        ArgumentNullException.ThrowIfNull(addon);

        return For(platform, addon.Id, addon.IconUri);
    }

    public static object For(IUiPlatform platform, string cacheKey, Uri source)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(cacheKey);
        ArgumentNullException.ThrowIfNull(source);

        if (!source.IsFile)
        {
            CachePaths[source] = Path.Combine(CacheFolder, string.Join('_', cacheKey.Split(Path.GetInvalidFileNameChars())) + ".png");
        }

        return platform.ImageFromUri(source, DisplayPixels);
    }

    public static async Task<byte[]?> ReadCachedAsync(Uri source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if ((source.IsFile ? source.LocalPath : CachePaths.GetValueOrDefault(source)) is not { } path)
        {
            return null;
        }

        try
        {
            return await File.ReadAllBytesAsync(path).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static Task<byte[]?> RefreshOnceAsync(Uri source) =>
        CachePaths.TryGetValue(source, out var path) ? Refreshes.GetOrAdd(source, _ => RefreshAsync(source, path)) : Task.FromResult<byte[]?>(null);

    private static async Task<byte[]?> RefreshAsync(Uri source, string path)
    {
        byte[]? bytes = null;
        try
        {
            using var response = await Http.GetAsync(source).ConfigureAwait(false);
            // A Static Web App fallback answers a missing path with index.html and a 200.
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
            {
                return null;
            }

            bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            Directory.CreateDirectory(CacheFolder);
            var temp = path + ".tmp";
            await File.WriteAllBytesAsync(temp, bytes).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Icon refresh for {source} failed: {ex.Message}");
        }

        return bytes;
    }
}
