using System.Text.RegularExpressions;

using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Steward.Core;

public sealed record LocalAddon(string FolderName, string Name, string? Version, string? Interface, IReadOnlyList<string> FoldedFolders);

public sealed record DeclaredAddonIds(int? CurseProjectId, string? WagoId, string? WowInterfaceId, int? TukUiProjectId = null, IReadOnlyList<string>? TukUiProjectFolders = null);

public static class LocalAddons
{
    private sealed record Candidate(string FolderName, string Name, string? Version, string? Interface, IReadOnlyList<string> Deps);

    public static IReadOnlyList<LocalAddon> Scan(string addOnsPath, IEnumerable<string> excludedFolders, ILogger? logger = null, int? clientInterface = null)
    {
        if (!Directory.Exists(addOnsPath))
        {
            return [];
        }

        var excluded = new HashSet<string>(excludedFolders, StringComparer.OrdinalIgnoreCase);
        var candidates = new Dictionary<string, Candidate>(StringComparer.OrdinalIgnoreCase);

        List<string> dirs;
        try
        {
            dirs = [.. Directory.EnumerateDirectories(addOnsPath)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger?.Warn(ex, $"Local addon scan skipped {addOnsPath}");
            return [];
        }

        foreach (var dir in dirs)
        {
            var folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(dir));
            if (excluded.Contains(folderName))
            {
                continue;
            }

            try
            {
                if (ReadCandidate(dir, folderName, clientInterface) is { } candidate)
                {
                    candidates[folderName] = candidate;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger?.Warn(ex, $"Local addon scan skipped {dir}");
            }
        }

        var targets = candidates.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.Deps.Where(candidates.ContainsKey).Select(dep => candidates[dep].FolderName).FirstOrDefault(),
            StringComparer.OrdinalIgnoreCase);

        var roots = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var folderName in candidates.Keys)
        {
            var root = ResolveRoot(folderName, targets);
            if (!roots.TryGetValue(root, out var members))
            {
                members = [];
                roots[root] = members;
            }

            if (!string.Equals(root, folderName, StringComparison.OrdinalIgnoreCase))
            {
                members.Add(folderName);
            }
        }

        var results = roots.Select(entry =>
        {
            var (candidate, folded) = (candidates[entry.Key], entry.Value);
            return new LocalAddon(
                candidate.FolderName,
                candidate.Name,
                candidate.Version,
                candidate.Interface,
                folded.OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList());
        });

        return results.OrderBy(addon => addon.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static bool IsAddon(string addOnsPath, string folderName)
    {
        var folderPath = Path.Combine(addOnsPath, folderName);
        return Directory.Exists(folderPath) && TopLevelToc(folderPath, folderName) is not null;
    }

    // The client takes both separators: QuestieTrace ships only QuestieTrace-Camelot.toc.
    public static List<string> FlavourTocs(string folderPath, string folderName)
    {
        try
        {
            return [.. Directory.EnumerateFiles(folderPath, folderName + "_*.toc")
                .Concat(Directory.EnumerateFiles(folderPath, folderName + "-*.toc"))
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Directory.Exists is true for a dangling junction, and an install can delete or lock a folder mid-scan
            return [];
        }
    }

    private static bool MatchesInterface(string tocPath, int clientInterface)
    {
        try
        {
            return TocFile.MatchesInterface(TocFile.ReadDirective(tocPath, "Interface"), clientInterface);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static string? TopLevelToc(string folderPath, string folderName, int? clientInterface = null)
    {
        var exact = Path.Combine(folderPath, folderName + ".toc");
        var suffixed = FlavourTocs(folderPath, folderName);

        if (clientInterface is { } client)
        {
            var match = suffixed.Concat(File.Exists(exact) ? [exact] : [])
                .FirstOrDefault(toc => MatchesInterface(toc, client));
            if (match is not null)
            {
                return match;
            }
        }

        return File.Exists(exact) ? exact : suffixed.FirstOrDefault();
    }

    public static LocalAddon? Read(string addOnsPath, string folderName, int? clientInterface = null)
    {
        var folderPath = Path.Combine(addOnsPath, folderName);
        try
        {
            return Directory.Exists(folderPath) && ReadCandidate(folderPath, folderName, clientInterface) is { } candidate
                ? new LocalAddon(candidate.FolderName, candidate.Name, candidate.Version, candidate.Interface, [])
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static DeclaredAddonIds? ReadDeclaredIds(string addOnsPath, string folderName, int? clientInterface = null)
    {
        var folderPath = Path.Combine(addOnsPath, folderName);
        if (!Directory.Exists(folderPath) || TopLevelToc(folderPath, folderName, clientInterface) is not { } tocPath)
        {
            return null;
        }

        try
        {
            return new DeclaredAddonIds(
                int.TryParse(TocFile.ReadDirective(tocPath, "X-Curse-Project-ID"), out var curseId) ? curseId : null,
                TocFile.ReadDirective(tocPath, "X-Wago-ID"),
                TocFile.ReadDirective(tocPath, "X-WoWI-ID"),
                int.TryParse(TocFile.ReadDirective(tocPath, "X-Tukui-ProjectID"), out var tukUiId) ? tukUiId : null,
                TocFile.ReadDirective(tocPath, "X-Tukui-ProjectFolders") is { } tukUiFolders ? [.. SplitDeps(tukUiFolders)] : null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static Candidate? ReadCandidate(string folderPath, string folderName, int? clientInterface)
    {
        if (TopLevelToc(folderPath, folderName, clientInterface) is not { } tocPath)
        {
            return null;
        }

        return new Candidate(
            folderName,
            StripColourCodes(TocFile.ReadDirective(tocPath, "Title")) ?? folderName,
            TocFile.ReadDirective(tocPath, "Version"),
            TocFile.ReadDirective(tocPath, "Interface"),
            [.. SplitDeps(TocFile.ReadDirective(tocPath, "Dependencies")), .. SplitDeps(TocFile.ReadDirective(tocPath, "RequiredDeps"))]);
    }

    private static IEnumerable<string> SplitDeps(string? value) =>
        value is null ? [] : value.Split(',').Select(v => v.Trim()).Where(v => v.Length > 0);

    private static string ResolveRoot(string name, Dictionary<string, string?> targets)
    {
        var path = new List<string>();
        var current = name;
        while (true)
        {
            if (path.Contains(current, StringComparer.OrdinalIgnoreCase))
            {
                return name;
            }

            path.Add(current);
            if (!targets.TryGetValue(current, out var next) || next is null)
            {
                return current;
            }

            current = next;
        }
    }

    private static string? StripColourCodes(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var stripped = Regex.Replace(value, @"\|c[0-9A-Fa-f]{8}|\|r|\|T[^|]*\|t|\|A[^|]*\|a", "").Trim();
        return stripped.Length == 0 ? null : stripped;
    }
}
