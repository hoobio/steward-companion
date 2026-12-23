using Microsoft.Extensions.Logging;

using Steward.App.Services;

namespace Steward.App.ViewModels;

internal sealed class SavedVariablesWatcherSet(string fileName, Action<string> changed, IUiPlatform platform, ILogger? logger) : IDisposable
{
    private readonly Dictionary<string, SavedVariablesWatcher?> _watchers = new(StringComparer.OrdinalIgnoreCase);

    public void Sync(IEnumerable<string> flavourPaths)
    {
        var wanted = flavourPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var gone in _watchers.Keys.Where(path => !wanted.Contains(path)).ToList())
        {
            _watchers.Remove(gone, out var watcher);
            watcher?.Dispose();
        }

        foreach (var path in wanted.Where(path => _watchers.TryAdd(path, null)))
        {
            StartAsync(path).LogFailures(logger, $"Watching {fileName} in {path}");
        }
    }

    public void Dispose() => Sync([]);

    private async Task StartAsync(string path)
    {
        SavedVariablesWatcher? watcher = null;
        try
        {
            watcher = await Task.Run(() => SavedVariablesWatcher.TryCreate(path, fileName, () => platform.TryEnqueue(() => changed(path)))).ConfigureAwait(true);
        }
        finally
        {
            if (!_watchers.TryGetValue(path, out var current) || current is not null)
            {
                watcher?.Dispose();
            }
            else if (watcher is null)
            {
                _watchers.Remove(path);
            }
            else
            {
                _watchers[path] = watcher;
            }
        }
    }
}
