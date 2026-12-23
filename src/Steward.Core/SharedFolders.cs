namespace Steward.Core;

public static class SharedFolders
{
    private sealed record Owner(string? MainFolder, IReadOnlyList<string> Folders);

    public static IReadOnlyList<string> Removable(
        AppState state, string flavourPath, string addOnsPath, IReadOnlyCollection<string> removedKeys, IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(removedKeys);
        var wanted = folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var owned = OtherOwners(state, flavourPath, removedKeys)
            .Where(owner => owner.MainFolder is { } main
                && owner.Folders.Intersect(wanted, StringComparer.OrdinalIgnoreCase).Any()
                && LocalAddons.IsAddon(addOnsPath, main))
            .SelectMany(owner => owner.Folders)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. wanted.Where(folder => !owned.Contains(folder))];
    }

    private static IEnumerable<Owner> OtherOwners(AppState state, string flavourPath, IReadOnlyCollection<string> removedKeys)
    {
        var prefix = AppStateStore.Key(flavourPath, string.Empty);
        var adopted = state.ProviderAddons?.GetValueOrDefault(flavourPath) ?? [];
        bool Stays(string key) => !removedKeys.Contains(key, StringComparer.OrdinalIgnoreCase);
        var installed = state.Installs
            .Where(install => install.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && Stays(install.Key))
            .Select(install => Installed(state, adopted, install.Key[prefix.Length..], install.Value.Folders));
        return installed.Concat(adopted
            .Where(record => AppStateStore.Key(flavourPath, record.Id) is var key && !state.Installs.ContainsKey(key) && Stays(key))
            .Select(record => new Owner(record.FolderName, CurseForgeAddons.Folders(record))));
    }

    private static Owner Installed(AppState state, List<ProviderAddonRecord> adopted, string addonId, IReadOnlyList<string>? folders)
    {
        var main = adopted.Find(record => string.Equals(record.Id, addonId, StringComparison.OrdinalIgnoreCase))?.FolderName
            ?? state.AddonCatalogue?.FirstOrDefault(addon => string.Equals(addon.Id, addonId, StringComparison.OrdinalIgnoreCase))?.FolderName
            ?? (folders is { Count: > 0 } ? CurseForgeAddons.PrimaryFolder(folders) : null);
        return new Owner(main, folders ?? (main is null ? [] : [main]));
    }
}
