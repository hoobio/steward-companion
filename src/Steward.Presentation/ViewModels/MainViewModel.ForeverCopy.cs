using CommunityToolkit.Mvvm.Input;

using Steward.App.Services;
using Steward.Core;
using Steward.Core.Diagnostics;

namespace Steward.App.ViewModels;

public sealed partial class MainViewModel
{
    private const string ForeverInstallBannerId = "forever-install";
    private static readonly bool ForeverInstallPreview = Environment.GetCommandLineArgs().Contains("--forever-install-preview", StringComparer.OrdinalIgnoreCase);

    public Func<ForeverCopyPlan, Func<IReadOnlyDictionary<string, string?>, Task<ForeverCopyPlan>>, Func<bool, bool, bool, bool, IReadOnlyDictionary<string, string?>, Task>, Task>? ShowForeverCopyDialog { get; set; }

    private int _foreverBannerCheck;

    private WowInstallViewModel? BetaInstall => PresentInstalls.FirstOrDefault(install => install.Install.ProductCode == ForeverLaunch.BetaProduct);

    public bool SyncFromBetaVisibility =>
        BetaInstall is not null && SelectedInstall is { IsMissing: false } install && install.Install.ProductCode == ForeverLaunch.LiveProduct;

    [RelayCommand]
    private Task SyncFromBetaAsync() =>
        SelectedInstall is { } live ? OpenForeverCopyAsync(live.Install) : Task.CompletedTask;

    private async Task ApplyForeverBannersAsync()
    {
        var check = ++_foreverBannerCheck;
        var beta = BetaInstall?.Install;
        var lives = Installs.Select(install => install.Install).Where(install => install.ProductCode == ForeverLaunch.LiveProduct && !install.IsMissing).ToList();
        var (battleNet, accountLive, legacyName) = await Task.Run(() =>
        {
            var live = beta is null ? null : lives.FirstOrDefault(install => ForeverCopy.NeedsAccountMigration(beta, install));
            return (BattleNet.Launcher(), live, live is null ? null : ForeverCopy.FirstLegacyAccount(live));
        }).ConfigureAwait(true);
        if (check != _foreverBannerCheck)
        {
            return;
        }

        var state = _stateStore.Load();
        var hintShown = _localBanners.Any(banner => banner.Id == ForeverInstallBannerId);
        var hintWanted = ForeverInstallPreview || (BetaInstall is not null
            && !Installs.Any(install => install.Install.ProductCode == ForeverLaunch.LiveProduct)
            && !(state.DismissedBanners ?? []).ContainsKey(ForeverInstallBannerId));
        if (hintWanted && !hintShown)
        {
            ShowLocalInfoBanner(
                "Install World of Warcraft: Forever",
                ForeverInstallBannerId,
                "Open Battle.net",
                battleNet is null ? null : () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(battleNet) { UseShellExecute = true }),
                ForeverInstallPreview ? null : () => RecordBannerDismissed(ForeverInstallBannerId),
                "The live client is now in the Battle.net app as \"Stress Test\". Install it to start managing your addons.");
        }
        else if (!hintWanted && hintShown)
        {
            _localBanners.RemoveAll(banner => banner.Id == ForeverInstallBannerId);
            RefreshBanners();
        }

        var accountBannerId = accountLive is null ? null : AccountNamesBannerId(accountLive.FlavourPath);
        var accountDismissed = accountBannerId is not null && (state.DismissedBanners ?? []).ContainsKey(accountBannerId);
        if (_localBanners.RemoveAll(banner => banner.Id.StartsWith(AccountNamesBannerPrefix, StringComparison.Ordinal) && (accountDismissed || banner.Id != accountBannerId)) > 0)
        {
            RefreshBanners();
        }

        if (accountLive is not null && !accountDismissed && !_localBanners.Any(banner => banner.Id == accountBannerId))
        {
            ShowLocalInfoBanner(
                "Choose a beta account for your Forever settings",
                accountBannerId,
                "Sync from beta",
                () => OpenForeverCopyAsync(accountLive).LogFailures(_logger, "Sync from beta"),
                () => RecordBannerDismissed(accountBannerId!),
                $"Forever uses your classic account name ({legacyName}), which the beta does not. Sync from the beta and choose which beta account to copy to {legacyName}.");
        }

        OnPropertyChanged(nameof(SyncFromBetaVisibility));
    }

    private const string AccountNamesBannerPrefix = "forever-account-names|";

    private static string AccountNamesBannerId(string livePath) => AccountNamesBannerPrefix + livePath;

    private void RecordBannerDismissed(string id) => _stateStore.Update(state =>
        state with { DismissedBanners = new Dictionary<string, int>(state.DismissedBanners ?? [], StringComparer.Ordinal) { [id] = 0 } });

    private const string ForeverCopyClientRunning = "Close World of Warcraft first. Steward cannot copy from the beta while the game is running.";

    private void ClearForeverCopyClientRunning()
    {
        if (StatusMessage == ForeverCopyClientRunning && !Installs.Any(install => install.IsClientRunning))
        {
            StatusMessage = null;
        }
    }

    private async Task<string?> ForeverCopyRefusalAsync(WowInstallViewModel beta, WowInstall live)
    {
        var clients = await Task.Run(WowClient.Snapshot).ConfigureAwait(true);
        if (WowClient.Find(beta.Install, clients) is not null || WowClient.Find(live, clients) is not null)
        {
            return ForeverCopyClientRunning;
        }

        return beta.IsAnyRowBusy || Installs.Any(install => string.Equals(install.FlavourPath, live.FlavourPath, StringComparison.OrdinalIgnoreCase) && install.IsAnyRowBusy)
            ? "Wait for the addon updates to finish, then try again."
            : null;
    }

    private async Task OpenForeverCopyAsync(WowInstall live)
    {
        if (BetaInstall is not { } beta || ShowForeverCopyDialog is not { } show)
        {
            return;
        }

        if (await ForeverCopyRefusalAsync(beta, live).ConfigureAwait(true) is { } refusal)
        {
            StatusMessage = refusal;
            return;
        }

        var managed = ManagedFolders(live.FlavourPath);
        ForeverCopyPlan plan;
        try
        {
            plan = await ReplanForeverCopyAsync(beta, live, managed, null).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Warn(ex, $"Could not compare {beta.FlavourPath} with {live.FlavourPath}");
            StatusMessage = $"Could not read the beta's files: {ex.Message}";
            return;
        }

        _logger.Info($"Forever copy offered: {plan.NewFolders.Count} folder(s) to copy, {plan.UpdatedFolders.Count} to update, {plan.SavedVariablesFiles.Count} saved variable file(s) and {plan.SettingsFiles.Count} settings file(s) newer on the beta, {plan.ClientSettings.Count} graphics and sound setting(s) differ");
        await show(
            plan,
            async accountMap =>
            {
                try
                {
                    return await ReplanForeverCopyAsync(beta, live, managed, accountMap).ConfigureAwait(true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _logger.Warn(ex, $"Could not compare {beta.FlavourPath} with {live.FlavourPath}");
                    StatusMessage = $"Could not read the beta's files: {ex.Message}";
                    return plan;
                }
            },
            (addons, savedVariables, settings, clientSettings, accountMap) => RunForeverCopyAsync(beta, live, managed, addons, savedVariables, settings, clientSettings, accountMap)).ConfigureAwait(true);
    }

    private static Task<ForeverCopyPlan> ReplanForeverCopyAsync(WowInstallViewModel beta, WowInstall live, IReadOnlyList<string> managed, IReadOnlyDictionary<string, string?>? accountMap) =>
        Task.Run(() => ForeverCopy.Plan(beta.Install, live, managed, accountMap));

    private async Task RunForeverCopyAsync(WowInstallViewModel beta, WowInstall live, IReadOnlyList<string> managed, bool addons, bool savedVariables, bool settings, bool clientSettings, IReadOnlyDictionary<string, string?> accountMap)
    {
        if (await ForeverCopyRefusalAsync(beta, live).ConfigureAwait(true) is { } refusal)
        {
            StatusMessage = refusal;
            return;
        }

        var accounts = string.Join(", ", accountMap.Select(entry => $"{entry.Key} -> {entry.Value ?? "none"}"));
        _logger.Info($"Forever copy from {beta.FlavourPath} to {live.FlavourPath}: addons {addons}, saved variables {savedVariables}, game settings {settings}, graphics and sound {clientSettings}, accounts [{accounts}]");
        ForeverCopyResult result;
        try
        {
            result = await Task.Run(() => ForeverCopy.Sync(beta.Install, live, managed, addons, savedVariables, settings, clientSettings,
                (path, ex) => _logger.Warn(ex, $"Forever copy could not write {path}"), accountMap)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Warn(ex, $"Forever copy to {live.FlavourPath} failed");
            StatusMessage = $"Could not copy from the beta: {ex.Message}";
            return;
        }

        _logger.Info($"Forever copy done: {result.Copied} copied, {result.Updated} updated, {result.SavedVariablesFiles} saved variable file(s), {result.SettingsFiles} settings file(s), {result.ClientSettings} graphics and sound setting(s), {result.Failures} failure(s)");
        var catalogue = _addons.Concat(_addonCatalogue ?? []).ToList();
        var versionType = CurseForgeVersionType(live);
        var present = await Task.Run(() => (Directory.Exists(live.AddOnsPath) ? Directory.EnumerateDirectories(live.AddOnsPath) : [])
            .Select(path => Path.GetFileName(path))
            .Where(folder => LocalAddons.IsAddon(live.AddOnsPath, folder))
            .ToHashSet(StringComparer.OrdinalIgnoreCase)).ConfigureAwait(true);
        _stateStore.Update(state => ForeverCopy.CarryState(
            state,
            beta.FlavourPath,
            live.FlavourPath,
            versionType,
            present.Contains,
            id => catalogue.FirstOrDefault(addon => string.Equals(addon.Id, id, StringComparison.OrdinalIgnoreCase))?.FolderName));
        if (accountMap.Values.Any(target => target is not null && ForeverCopy.IsLegacyAccountName(target)) && result.SavedVariablesFiles + result.SettingsFiles > 0)
        {
            RecordBannerDismissed(AccountNamesBannerId(live.FlavourPath));
        }

        await ApplyForeverBannersAsync().ConfigureAwait(true);

        if (Installs.FirstOrDefault(install => string.Equals(install.FlavourPath, live.FlavourPath, StringComparison.OrdinalIgnoreCase)) is { } liveInstall)
        {
            ReplaceInstall(liveInstall, liveInstall.Install, liveInstall.IsAddedByUser);
            RecomputeSummary();
            ProbeAddedProviderAddonsAsync(ProviderAddons(live.FlavourPath)).LogFailures(_logger, "Checking copied addons");
        }

        var parts = new[]
        {
            result.Copied > 0 ? $"{result.Copied} {(result.Copied == 1 ? "addon" : "addons")} copied" : null,
            result.Updated > 0 ? $"{result.Updated} updated" : null,
            result.SavedVariablesFiles > 0 ? $"{result.SavedVariablesFiles} saved variable {(result.SavedVariablesFiles == 1 ? "file" : "files")}" : null,
            result.SettingsFiles > 0 ? $"{result.SettingsFiles} game settings {(result.SettingsFiles == 1 ? "file" : "files")}" : null,
            result.ClientSettings > 0 ? $"{result.ClientSettings} graphics and sound {(result.ClientSettings == 1 ? "setting" : "settings")}" : null,
        }.OfType<string>().ToList();
        ShowToast(parts.Count > 0 ? $"Synced from the beta: {string.Join(", ", parts)}." : "Synced from the beta: nothing on the beta was newer.");
        if (result.Failures > 0)
        {
            StatusMessage = $"{result.Failures} {(result.Failures == 1 ? "file" : "files")} could not be copied from the beta. The log names each one.";
        }
    }

    private IReadOnlyList<string> ManagedFolders(string flavourPath)
    {
        var prefix = AppStateStore.Key(flavourPath, string.Empty);
        return
        [
            .. _addons.Concat(_addonCatalogue ?? []).Select(addon => addon.FolderName),
            StewardGuidesAddon.FolderName,
            .. ProviderRecords(flavourPath).SelectMany(CurseForgeAddons.Folders),
            .. _stateStore.Load().Installs
                .Where(entry => entry.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .SelectMany(entry => entry.Value.Folders ?? []),
        ];
    }
}
