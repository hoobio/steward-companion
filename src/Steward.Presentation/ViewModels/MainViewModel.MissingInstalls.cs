using CommunityToolkit.Mvvm.Input;

using Steward.App.Services;
using Steward.Core;
using Steward.Core.Diagnostics;

namespace Steward.App.ViewModels;

public sealed partial class MainViewModel
{
    private const string MissingBannerPrefix = "missing-install|";

    private HashSet<string> _missingInstalls = new(StringComparer.OrdinalIgnoreCase);

    private IEnumerable<WowInstallViewModel> PresentInstalls => Installs.Where(install => !install.IsMissing);

    public bool MissingInstallVisibility => SelectedInstall is { IsMissing: true };

    public string MissingInstallBody => SelectedInstall is { IsMissing: true } install
        ? $"Steward cannot find {install.FlavourPath}. Remove the install, or restore the folder and refresh."
        : "";

    private async Task DetectMissingInstallsAsync()
    {
        var state = _stateStore.Load();
        var report = await Task.Run(() => MissingInstalls.Detect(state, DateTimeOffset.Now, Directory.Exists, InstallVolume.IsPresent)).ConfigureAwait(true);
        _stateStore.Update(current => current with { MissingSince = report.State.MissingSince });

        foreach (var path in report.DueForRemoval)
        {
            _logger.Info($"Removing install {path}: its folder has been missing since {report.State.MissingSince[path]:u}");
            RemoveInstall(path);
        }

        _missingInstalls = new HashSet<string>(report.Missing.Except(report.DueForRemoval, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
    }

    private async Task DropVanishedInstallsAsync()
    {
        var added = _stateStore.Load().AddedInstalls;
        var found = Installs.Where(install => !added.Contains(install.FlavourPath, StringComparer.OrdinalIgnoreCase)).ToList();
        var vanished = await Task.Run(() => found.Where(install => !Directory.Exists(install.FlavourPath)).ToList()).ConfigureAwait(true);
        foreach (var install in vanished.Where(Installs.Contains))
        {
            _logger.Info($"Dropping install {install.FlavourPath}: its folder no longer exists");
            DetachInstall(install);
        }

        SyncCharacterSyncRows();
    }

    private async Task ApplyMissingInstallsAsync()
    {
        await DetectMissingInstallsAsync().ConfigureAwait(true);
        await DropVanishedInstallsAsync().ConfigureAwait(true);

        var state = _stateStore.Load();
        var products = _supportedProducts;
        var changed = Installs.Where(install => install.IsMissing != _missingInstalls.Contains(install.FlavourPath)).ToList();
        var rebuilds = await Task.Run(() => changed.ConvertAll(install => (Install: install, Rebuilt: install.IsMissing
            ? WowInstalls.FromFlavourPath(install.FlavourPath, products, state.InstallProducts)
            : WowInstalls.MissingFromPath(install.FlavourPath, products, state.InstallProducts)))).ConfigureAwait(true);
        foreach (var (install, rebuilt) in rebuilds)
        {
            if (rebuilt is not null && Installs.Contains(install))
            {
                ReplaceInstall(install, rebuilt);
            }
        }

        EnsureSelection();
        ShowMissingInstallBanners();
        RecomputeSummary();
    }

    private void ReplaceInstall(WowInstallViewModel install, WowInstall rebuilt, bool isAddedByUser = true)
    {
        var index = Installs.IndexOf(install);
        var wasSelected = SelectedInstall == install;
        DetachInstall(install);
        var replacement = AddInstall(rebuilt, isAddedByUser);
        Installs.Move(Installs.IndexOf(replacement), Math.Clamp(index, 0, Installs.Count - 1));
        replacement.ApplyStatus(_status, background: false);
        if (wasSelected)
        {
            SelectedInstall = replacement;
        }
    }

    private void ShowMissingInstallBanners()
    {
        _localBanners.RemoveAll(banner =>
            banner.Id.StartsWith(MissingBannerPrefix, StringComparison.Ordinal)
            && !_missingInstalls.Contains(banner.Id[MissingBannerPrefix.Length..]));

        var state = _stateStore.Load();
        foreach (var install in Installs.Where(install => install.IsMissing))
        {
            var path = install.FlavourPath;
            var id = MissingBannerPrefix + path;
            var episode = $"{id}|{state.MissingSince.GetValueOrDefault(path).UtcTicks}";
            if ((state.DismissedBanners ?? []).ContainsKey(episode) || _localBanners.Any(banner => banner.Id == id))
            {
                continue;
            }

            ShowLocalInfoBanner(
                $"{install.Label}'s folder no longer exists.",
                id,
                "Remove",
                () => ConfirmRemoveInstallAsync(path).LogFailures(_logger, $"Removing install {path}"),
                () => RecordBannerDismissed(episode));
        }

        RefreshBanners();
    }

    private async Task ConfirmRemoveInstallAsync(string flavourPath)
    {
        if (Installs.FirstOrDefault(install => string.Equals(install.FlavourPath, flavourPath, StringComparison.OrdinalIgnoreCase)) is not { } install
            || ShowConfirmDialog is not { } show)
        {
            return;
        }

        if (await show($"Remove {install.Label}?", $"Steward stops managing {flavourPath}. Nothing in that folder is deleted.", "Remove").ConfigureAwait(true))
        {
            RemoveInstall(flavourPath);
        }
    }

    [RelayCommand]
    private Task RemoveSelectedInstallAsync() =>
        SelectedInstall is { } install ? ConfirmRemoveInstallAsync(install.FlavourPath) : Task.CompletedTask;
}
