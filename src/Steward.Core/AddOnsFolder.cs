using System.Collections.Concurrent;

using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Steward.Core;

internal static class AddOnsFolder
{
    private static readonly ConcurrentDictionary<string, Lock> Locks = new(StringComparer.OrdinalIgnoreCase);

    private static readonly EnumerationOptions Everything = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

    private static readonly EnumerationOptions Tree = new() { AttributesToSkip = 0, IgnoreInaccessible = false, RecurseSubdirectories = true };

    private static readonly StringComparer PathNames = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    public static Lock WriteLock(string addOnsPath) => Locks.GetOrAdd(LockKey(addOnsPath), _ => new Lock());

    public static void WithBothLocks(string first, string second, Action action)
    {
        var (outer, inner) = string.Compare(LockKey(first), LockKey(second), StringComparison.OrdinalIgnoreCase) <= 0 ? (first, second) : (second, first);
        lock (WriteLock(outer))
        {
            lock (WriteLock(inner))
            {
                action();
            }
        }
    }

    // Two game versions can share one AddOns folder through a junction, so the key is the folder a link leads to.
    private static string LockKey(string addOnsPath)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(addOnsPath));
        try
        {
            return Resolved(new DirectoryInfo(full));
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            return full;
        }
    }

    private static string Resolved(DirectoryInfo folder) =>
        folder.ResolveLinkTarget(returnFinalTarget: true) is { } target ? Path.TrimEndingDirectorySeparator(target.FullName)
        : folder.Parent is { } parent ? Path.Combine(Resolved(parent), folder.Name)
        : folder.FullName;

    public static IReadOnlyList<string> Shipped(AddOnsStaging staging) => [.. Directory.GetDirectories(staging.Incoming).Select(folder => Path.GetFileName(folder))];

    public static void Swap(string addOnsPath, AddOnsStaging staging, IReadOnlyList<string> folders, FileRetry retry, ILogger logger)
    {
        var shipped = Shipped(staging);
        List<string> names = [.. shipped, .. folders.Except(shipped, StringComparer.OrdinalIgnoreCase)];
        AddonUpdater.RefuseUnsafeFolders(addOnsPath, names);
        ForEachFolder(addOnsPath, names, folder =>
        {
            Directory.CreateDirectory(addOnsPath);
            var target = Path.Combine(addOnsPath, folder);
            var aside = Path.Combine(staging.Outgoing, folder);
            if (shipped.Contains(folder))
            {
                Place(Path.Combine(staging.Incoming, folder), target, aside, staging, retry, logger);
            }
            else
            {
                Remove(target, aside, retry, logger);
            }
        });
    }

    public static void Uninstall(string addOnsPath, IReadOnlyList<string> folders, FileRetry retry, ILogger logger)
    {
        AddonUpdater.RefuseUnsafeFolders(addOnsPath, folders);
        List<string> present = [.. folders.Where(folder => Directory.Exists(Path.Combine(addOnsPath, folder)))];
        if (present.Count == 0)
        {
            return;
        }

        using var staging = AddOnsStaging.Create(addOnsPath);
        ForEachFolder(addOnsPath, present, folder => Remove(Path.Combine(addOnsPath, folder), Path.Combine(staging.Outgoing, folder), retry, logger));
    }

    private static void ForEachFolder(string addOnsPath, IReadOnlyList<string> folders, Action<string> action)
    {
        Exception? first = null;
        lock (WriteLock(addOnsPath))
        {
            foreach (var folder in folders)
            {
                try
                {
                    action(folder);
                }
                catch (Exception ex) when (FileRetry.IsFileError(ex))
                {
                    first ??= ex;
                }
            }
        }

        if (first is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(first);
        }
    }

    private static void Place(string staged, string target, string aside, AddOnsStaging staging, FileRetry retry, ILogger logger)
    {
        var existed = Directory.Exists(target);
        var free = MoveAside(target, aside, retry);
        if (free)
        {
            try
            {
                retry.Run(() => Directory.Move(staged, target));
                return;
            }
            catch (Exception ex) when (FileRetry.IsFileError(ex))
            {
                logger.Info($"Could not move the staged folder to {target} ({ex.Message}); copying its files instead");
            }
        }
        else
        {
            logger.Info($"{target} is in use; replacing its files in place");
        }

        try
        {
            Overlay(staged, target, retry, logger);
        }
        catch (Exception ex) when (free && existed &&FileRetry.IsFileError(ex))
        {
            if (!TryRestore(aside, target, retry.Renewed()))
            {
                staging.Keep(aside, retry.Renewed(), logger);
            }

            throw;
        }
    }

    private static bool TryRestore(string aside, string target, FileRetry retry)
    {
        try
        {
            retry.Run(() =>
            {
                DeleteTree(target, new FileRetry(TimeSpan.Zero));
                Directory.Move(aside, target);
            });
            return true;
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            return false;
        }
    }

    private static bool MoveAside(string path, string aside, FileRetry retry)
    {
        if (!Directory.Exists(path))
        {
            return true;
        }

        try
        {
            // On a junction or symlink this renames the link itself, so a failed install can put it back with no access to its target.
            retry.Run(() => Directory.Move(path, aside));
            return true;
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            return !Directory.Exists(path);
        }
    }

    internal static void Overlay(string staged, string target, FileRetry retry, ILogger logger)
    {
        RefuseLink(target);
        if (Directory.Exists(target))
        {
            retry.Run(() => RemoveNestedLinks(target));
        }

        List<string> files = [.. Directory.EnumerateFiles(staged, "*", Tree).Select(file => Path.GetRelativePath(staged, file))];
        bool Put(string file) => TryPlaceFile(Path.Combine(staged, file), Path.Combine(target, file));

        // The TOC holds the version Steward reads, so it goes last: while a file could not be replaced, the row still offers the update.
        var held = retry.RunAll(files.Where(file => !IsToc(file)), Put);
        held = held.Count > 0 ? held : retry.RunAll(files.Where(IsToc), Put);
        if (held.Count > 0)
        {
            throw new IOException($"{held.Count} of {files.Count} files in {target} are in use by another program and could not be replaced, {held[0]} first");
        }

        var kept = files.ToHashSet(PathNames);
        var extra = retry.RunAll(Directory.EnumerateFiles(target, "*", Tree).Where(file => !kept.Contains(Path.GetRelativePath(target, file))), FileRetry.TryDelete);
        if (extra.Count > 0)
        {
            logger.Warn(null, $"{extra.Count} old files stay in {target} because another program uses them, {extra[0]} first");
        }

        foreach (var folder in Directory.GetDirectories(target, "*", Tree).OrderByDescending(folder => folder.Length).Where(folder => !Directory.EnumerateFileSystemEntries(folder).Any()))
        {
            TryDeleteEmpty(folder);
        }
    }

    private static void Remove(string target, string aside, FileRetry retry, ILogger logger)
    {
        if (AddonUpdater.IsLink(target))
        {
            retry.Run(() => Directory.Delete(target));
            return;
        }

        if (MoveAside(target, aside, retry))
        {
            return;
        }

        var left = DeleteInPlace(target, retry);
        if (left.Count > 0)
        {
            logger.Warn(null, $"{left.Count} files stay in {target} because another program uses them, {left[0]} first; the game no longer loads the addon");
        }
    }

    // Without a TOC the game does not load a folder, so the TOCs go first and a folder whose TOC is held stays whole.
    public static IReadOnlyList<string> DeleteInPlace(string folder, FileRetry retry)
    {
        RefuseLink(folder);
        List<string> tocs = [.. Directory.EnumerateFiles(folder, "*", Everything).Where(IsToc)];
        var held = retry.RunAll(tocs, FileRetry.TryDelete);
        if (held.Count > 0)
        {
            throw new IOException($"{held[0]} is in use by another program and could not be deleted");
        }

        var left = DeleteTree(folder, retry);
        return tocs.Count > 0 || left.Count == 0
            ? left
            : throw new IOException($"{left[0]} is in use by another program and could not be deleted");
    }

    public static IReadOnlyList<string> DeleteTree(string folder, FileRetry retry)
    {
        List<string> left = [];
        retry.RunAll([folder], path =>
        {
            left.Clear();
            if (Directory.Exists(path))
            {
                DeleteEntry(new DirectoryInfo(path), left);
            }

            return left.Count == 0;
        });
        return left;
    }

    private static void DeleteEntry(FileSystemInfo entry, List<string> left)
    {
        try
        {
            if (!entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                if (entry is DirectoryInfo folder)
                {
                    var before = left.Count;
                    foreach (var child in folder.GetFileSystemInfos("*", Everything))
                    {
                        DeleteEntry(child, left);
                    }

                    if (left.Count > before)
                    {
                        return;
                    }
                }

                if (entry.Attributes.HasFlag(FileAttributes.ReadOnly))
                {
                    entry.Attributes &= ~FileAttributes.ReadOnly;
                }
            }

            entry.Delete();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            left.Add(entry.FullName);
        }
    }

    private static void RemoveNestedLinks(string folder)
    {
        foreach (var directory in new DirectoryInfo(folder).GetDirectories("*", Everything))
        {
            if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                directory.Delete();
            }
            else
            {
                RemoveNestedLinks(directory.FullName);
            }
        }
    }

    private static bool TryPlaceFile(string source, string target)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (File.Exists(target) && FileRetry.IsReparsePoint(target))
            {
                File.Delete(target);
            }

            FileRetry.ClearReadOnly(target);
            try
            {
                File.Move(source, target, overwrite: true);
            }
            catch (Exception ex) when (FileRetry.IsFileError(ex))
            {
                File.Copy(source, target, overwrite: true);
            }

            return true;
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            return SameContents(source, target);
        }
    }

    private static bool SameContents(string first, string second)
    {
        try
        {
            return new FileInfo(first).Length == new FileInfo(second).Length && File.ReadAllBytes(first).AsSpan().SequenceEqual(File.ReadAllBytes(second));
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
            return false;
        }
    }

    private static void TryDeleteEmpty(string folder)
    {
        try
        {
            Directory.Delete(folder);
        }
        catch (Exception ex) when (FileRetry.IsFileError(ex))
        {
        }
    }

    private static void RefuseLink(string folder)
    {
        if (AddonUpdater.IsLink(folder))
        {
            throw new IOException($"{folder} is a link that could not be removed");
        }
    }

    private static bool IsToc(string file) => file.EndsWith(".toc", StringComparison.OrdinalIgnoreCase);
}
