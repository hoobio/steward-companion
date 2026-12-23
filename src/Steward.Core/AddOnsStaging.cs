using System.Collections.Concurrent;

using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Steward.Core;

internal sealed class AddOnsStaging : IDisposable
{
    internal const string FolderName = ".steward-staging";

    internal const string KeptMarker = "kept";

    internal static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);

    private static readonly Lock Gate = new();

    private static readonly ConcurrentDictionary<string, byte> Active = new(StringComparer.OrdinalIgnoreCase);

    private readonly string _root;
    private readonly string _removedFolder;
    private readonly HashSet<string> _kept = new(StringComparer.OrdinalIgnoreCase);

    private AddOnsStaging(string parent, string removedFolder)
    {
        _root = Path.Combine(parent, Guid.NewGuid().ToString("N")[..12]);
        _removedFolder = removedFolder;
        Incoming = Path.Combine(_root, "new");
        Outgoing = OutgoingIn(_root);
        lock (Gate)
        {
            Directory.CreateDirectory(Incoming);
            Directory.CreateDirectory(Outgoing);
            Active[_root] = 0;
        }
    }

    public string Incoming { get; }

    public string Outgoing { get; }

    // Beside AddOns, never in it: the same volume makes the swap a rename, and the game does not list Interface for addons.
    public static string ParentFor(string addOnsPath) =>
        Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(addOnsPath))) ?? Path.GetTempPath(), FolderName);

    public static AddOnsStaging Create(string addOnsPath, string? removedFolder = null)
    {
        var parent = ParentFor(addOnsPath);
        var removed = removedFolder ?? AddonRecycler.RemovedFolder;
        try
        {
            DeleteStale(parent, removed);
            return new AddOnsStaging(parent, removed);
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            return new AddOnsStaging(Path.Combine(Path.GetTempPath(), FolderName), removed);
        }
    }

    public void Keep(string aside, FileRetry retry, ILogger logger)
    {
        try
        {
            logger.Warn(null, $"The old {Path.GetFileName(aside)} could not be put back; it was moved to {AddonRecycler.BackUp(aside, _removedFolder, retry)}");
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            _kept.Add(aside);
            logger.Warn(ex, $"The old {Path.GetFileName(aside)} could not be put back; it stays in {aside}");
            try
            {
                Directory.CreateDirectory(Path.Combine(_root, KeptMarker));
            }
            catch (Exception marker) when (FileRetry.IsFileError(marker))
            {
                logger.Warn(marker, $"Could not mark {_root} as kept");
            }
        }
    }

    public void Dispose()
    {
        IEnumerable<string> spent = _kept.Count == 0 ? [_root] : [Incoming, .. Directory.GetDirectories(Outgoing).Where(folder => !_kept.Contains(folder))];
        foreach (var folder in spent)
        {
            AddOnsFolder.DeleteTree(folder, FileRetry.Short());
        }

        lock (Gate)
        {
            Active.TryRemove(_root, out _);
            try
            {
                Directory.Delete(Path.GetDirectoryName(_root)!);
            }
            catch (Exception ex) when (FileRetry.IsFileError(ex))
            {
            }
        }
    }

    private static string OutgoingIn(string root) => Path.Combine(root, "old");

    private static void DeleteStale(string parent, string removedFolder)
    {
        if (!Directory.Exists(parent))
        {
            return;
        }

        foreach (var folder in new DirectoryInfo(parent).GetDirectories().Where(folder => !Active.ContainsKey(folder.FullName) && DateTime.UtcNow - folder.LastWriteTimeUtc > StaleAfter))
        {
            if (!Directory.Exists(Path.Combine(folder.FullName, KeptMarker)) || TryBackUpKept(OutgoingIn(folder.FullName), removedFolder))
            {
                AddOnsFolder.DeleteTree(folder.FullName, new FileRetry(TimeSpan.Zero));
            }
        }
    }

    private static bool TryBackUpKept(string outgoing, string removedFolder)
    {
        try
        {
            foreach (var folder in Directory.Exists(outgoing) ? Directory.GetDirectories(outgoing) : [])
            {
                AddonRecycler.BackUp(folder, removedFolder, new FileRetry(TimeSpan.Zero));
            }

            return true;
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            return false;
        }
    }
}
