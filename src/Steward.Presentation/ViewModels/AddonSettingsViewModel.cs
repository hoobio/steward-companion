using System.Collections.ObjectModel;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Logging;

using Steward.App.Services;
using Steward.Core;
using Steward.Core.Diagnostics;

namespace Steward.App.ViewModels;

public sealed partial class AddonSettingsViewModel : ObservableObject
{
    public const string AddonId = "hoobiscripts";

    public const string NoAccountMessage = "Log in to World of Warcraft once to create an account folder";

    public const string ExportDescriptionText = "Opens guild.hoobi.io with this account's addon settings, talent plans and action bar plans";

    private const int MaxQueued = 4;

    private readonly MainViewModel _main;
    private readonly ILogger _logger;
    private readonly Queue<string> _queued = new();

    internal AddonSettingsViewModel(MainViewModel main, AddonUpdater updater, IUiPlatform platform, ILogger logger)
    {
        _main = main;
        _logger = logger;
        FetchSchema = updater.GetSettingsSchemaAsync;
        ReadClipboard = platform.GetClipboardTextAsync;
        Initializing = () => main.InitializeCommand.ExecutionTask;
        InstallsKnown = () => main.InstallsKnown;
        main.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MainViewModel.SelectedInstall) or nameof(MainViewModel.AddonSettingsVisibility))
            {
                RefreshAccounts();
            }
        };
    }

    internal Func<ManagedAddon, string, CancellationToken, Task<SettingsSchema?>> FetchSchema { get; set; }

    internal Func<WowInstall, bool> IsRunning { get; set; } = WowClient.IsRunning;

    internal Func<Task<string?>> ReadClipboard { get; set; }

    internal Func<DateTimeOffset> Now { get; set; } = () => DateTimeOffset.UtcNow;

    internal Func<Task?> Initializing { get; set; }

    internal Func<Task> InstallsKnown { get; set; }

    public Func<SettingsImportSession, Task<IReadOnlyList<SettingsImportItem>?>>? ShowImport { get; set; }

    public Func<string, Func<string, string?>, Task<string?>>? ShowPaste { get; set; }

    public Func<string, Task>? ShowError { get; set; }

    public Action? BringToFront { get; set; }

    public const string NoUnboundInstallMessage = "No World of Warcraft: Forever install here has Hoobi Scripts";

    public ObservableCollection<ForeverCopyAccount> Accounts { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExportDescription), nameof(CanExport))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial ForeverCopyAccount? SelectedAccount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExport))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(PasteCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExportDescription))]
    public partial string? Status { get; set; }

    public string ExportDescription => Status ?? (SelectedAccount is null ? NoAccountMessage : ExportDescriptionText);

    private Task _accountsRefresh = Task.CompletedTask;
    private int _accountsGeneration;

    public void RefreshAccounts()
    {
        _accountsRefresh = RefreshAccountsAsync();
        _accountsRefresh.LogFailures(_logger, "Listing World of Warcraft accounts");
    }

    private async Task RefreshAccountsAsync()
    {
        var generation = ++_accountsGeneration;
        List<ForeverCopyAccount> accounts = [];
        if (_main.SelectedInstall is { IsMissing: false, Install: var install })
        {
            try
            {
                accounts = await Task.Run(() => ForeverCopy.Accounts(install)).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Warn(ex, $"Could not list the World of Warcraft accounts in {install.FlavourPath}");
            }
        }

        if (generation != _accountsGeneration || accounts.Select(Describe).SequenceEqual(Accounts.Select(Describe)))
        {
            return;
        }

        var previous = SelectedAccount?.Folder;
        Accounts.Clear();
        foreach (var account in accounts)
        {
            Accounts.Add(account);
        }

        SelectedAccount = Accounts.FirstOrDefault(account => string.Equals(account.Folder, previous, StringComparison.OrdinalIgnoreCase)) ?? Accounts.FirstOrDefault();
    }

    private static string Describe(ForeverCopyAccount account) => $"{account.Folder}|{account.FoundIn}|{string.Join(',', account.Characters)}";

    public bool CanExport => !IsBusy && SelectedAccount is not null;

    private bool CanPaste => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task ExportAsync()
    {
        await _accountsRefresh.ConfigureAwait(true);
        if (_main.SelectedInstall is not { } install || SelectedAccount is not { } account)
        {
            return;
        }

        await ExportGuardedAsync(install, account.Folder).ConfigureAwait(true);
    }

    public async Task OpenAsync(AddonRowViewModel row)
    {
        await _accountsRefresh.ConfigureAwait(true);
        if (_main.SelectedInstall is not { } install || SelectedAccount is not { } account)
        {
            await ReportAsync(NoAccountMessage).ConfigureAwait(true);
            return;
        }

        await ExportGuardedAsync(install, account.Folder, $"{row.Addon.FolderName}.0").ConfigureAwait(true);
        if (Status is { } failure)
        {
            await ReportAsync(failure).ConfigureAwait(true);
        }
    }

    private async Task ExportGuardedAsync(WowInstallViewModel install, string account, string? view = null)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await ExportAsync(install, account, view).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }

        await RunQueuedAsync().ConfigureAwait(true);
    }

    private async Task ExportAsync(WowInstallViewModel install, string account, string? view)
    {
        try
        {
            var (settings, sources) = await LoadAsync(install, account).ConfigureAwait(true);
            var json = await Task.Run(() => AddonSettingsExport.Build(settings, sources, install.GameVersionName ?? install.Label, Now().ToUnixTimeSeconds())).ConfigureAwait(true);
            var url = AddonSettingsPayload.ExportUrl(AddonSettingsPayload.Encode(json), view);
            if (url.Length > AddonSettingsPayload.MaxExportUrlLength)
            {
                _logger.Info($"Addon settings export of {url.Length} characters refused");
                Status = AddonSettingsPayload.TooLarge;
                return;
            }

            _logger.Info($"Addon settings export opened ({url.Length} characters, {sources.Count} addons)");
            Status = null;
            ShellOpen.Open(url);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            _logger.Warn(ex, "Addon settings export failed");
            Status = $"Could not export: {ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanPaste))]
    private async Task PasteAsync()
    {
        var clipboard = await ReadClipboard().ConfigureAwait(true);
        if (ShowPaste is not { } show || await show(clipboard ?? "", LinkError).ConfigureAwait(true) is not { } text)
        {
            return;
        }

        await ImportAsync(text).ConfigureAwait(true);
    }

    private static string? LinkError(string text)
    {
        try
        {
            ParseLink(text);
            return null;
        }
        catch (FormatException ex)
        {
            return ex.Message;
        }
    }

    private static SettingsImportPayload ParseLink(string text) => AddonSettingsImport.Parse(AddonSettingsPayload.Decode(AddonSettingsPayload.FromLink(text)));

    public async Task ReceiveLinkAsync(string link)
    {
        ArgumentNullException.ThrowIfNull(link);
        _logger.Info($"Addon settings import link received ({link.Length} characters)");
        BringToFront?.Invoke();
        if (Initializing() is { } initializing)
        {
            await Task.WhenAny(InstallsKnown(), initializing).ConfigureAwait(true);
        }

        await ImportAsync(link).ConfigureAwait(true);
    }

    private async Task ReportAsync(string message)
    {
        Status = message;
        if (ShowError is { } show)
        {
            await show(message).ConfigureAwait(true);
        }
    }

    private async Task ImportAsync(string text)
    {
        if (IsBusy)
        {
            if (_queued.Count >= MaxQueued)
            {
                await ReportAsync("Too many import links at once; send this one again").ConfigureAwait(true);
                return;
            }

            _queued.Enqueue(text);
            _logger.Info($"Addon settings import queued behind the one in progress ({_queued.Count} waiting)");
            return;
        }

        IsBusy = true;
        try
        {
            await ImportOneAsync(text).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.Warn(ex, "Addon settings import failed");
            await ReportAsync(ex.Message).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }

        await RunQueuedAsync().ConfigureAwait(true);
    }

    private async Task RunQueuedAsync()
    {
        if (!IsBusy && _queued.TryDequeue(out var next))
        {
            await ImportAsync(next).ConfigureAwait(true);
        }
    }

    private async Task ImportOneAsync(string text)
    {
        Status = null;
        SettingsImportPayload payload;
        try
        {
            payload = await Task.Run(() => ParseLink(text)).ConfigureAwait(true);
        }
        catch (FormatException ex)
        {
            _logger.Info($"Addon settings import refused: {ex.Message}");
            await ReportAsync(ex.Message).ConfigureAwait(true);
            return;
        }

        SettingsImportSession session;
        if (payload.Account is { } boundAccount)
        {
            var candidates = _main.Installs.Where(candidate => !candidate.IsMissing && candidate.Install.ProductCode == payload.Product).ToList();
            var install = await Task.Run(() => candidates.Find(candidate => Directory.Exists(AddonSettings.AccountFolder(candidate.FlavourPath, boundAccount)))).ConfigureAwait(true);
            if (install is null)
            {
                await ReportAsync($"No World of Warcraft install here has the account {boundAccount}").ConfigureAwait(true);
                return;
            }

            if (await Task.Run(() => IsRunning(install.Install)).ConfigureAwait(true))
            {
                await ReportAsync(AddonSettings.RunningMessage).ConfigureAwait(true);
                return;
            }

            session = new SettingsImportSession(payload, [install], install, PreviewAsync, _logger);
        }
        else
        {
            var installs = _main.Installs.Where(IsUnboundTarget).ToList();
            if (installs.Count == 0)
            {
                await ReportAsync(NoUnboundInstallMessage).ConfigureAwait(true);
                return;
            }

            session = new SettingsImportSession(payload, installs, installs.Contains(_main.SelectedInstall!) ? _main.SelectedInstall : installs[0], PreviewAsync, _logger);
        }

        await session.Loading.ConfigureAwait(true);
        if (ShowImport is not { } show || await show(session).ConfigureAwait(true) is not { } chosen || session.Current is not { } target)
        {
            _logger.Info("Addon settings import cancelled");
            return;
        }

        if (await Task.Run(() => IsRunning(target.Install.Install)).ConfigureAwait(true))
        {
            await ReportAsync(AddonSettings.RunningMessage).ConfigureAwait(true);
            return;
        }

        var applied = await Task.Run(() => AddonSettingsImport.Apply(target.Preview, target.Settings, target.Sources, chosen, () => IsRunning(target.Install.Install))).ConfigureAwait(true);
        _logger.Info($"Addon settings import applied {applied} changes to {target.Install.FlavourPath}");
        _main.ShowLocalInfoBanner(
            $"Imported {applied} {(applied == 1 ? "change" : "changes")} to {target.Account} on {target.Install.Label}. The game reads them at the next login.",
            actionLabel: "Export again",
            action: () => ExportGuardedAsync(target.Install, target.Account).LogFailures(_logger, "Addon settings export"));
    }

    private bool IsUnboundTarget(WowInstallViewModel install) =>
        !install.IsMissing
        && ForeverLaunch.IsForever(install.Install.ProductCode)
        && install.AddonRows.Any(row => string.Equals(row.AddonId, AddonId, StringComparison.OrdinalIgnoreCase) && row.IsInstalled);

    private async Task<SettingsImportTarget> PreviewAsync(SettingsImportPayload payload, WowInstallViewModel install, string account)
    {
        var (settings, sources) = await LoadAsync(install, account).ConfigureAwait(true);
        var preview = await Task.Run(() => IsRunning(install.Install)).ConfigureAwait(true)
            ? new SettingsImport(payload.Product, account, [new SettingsImportItem { Addon = settings.TitleOf(SettingsAccount.CoreGlobal), Page = "", Label = install.Label, Status = SettingsImportStatus.Refused, Reason = AddonSettings.RunningMessage }])
            : await Task.Run(() => AddonSettingsImport.Preview(payload, settings, sources)).ConfigureAwait(true);
        _logger.Info($"Addon settings import for {install.FlavourPath}: {preview.Items.Count(item => item.Status == SettingsImportStatus.Ready)} ready, "
            + $"{preview.Items.Count(item => item.Status == SettingsImportStatus.Conflict)} changed in game, {preview.Items.Count(item => item.Status == SettingsImportStatus.Refused)} refused");
        return new SettingsImportTarget(install, account, settings, sources, preview);
    }

    private async Task<(SettingsAccount Settings, IReadOnlyList<SettingsSource> Sources)> LoadAsync(WowInstallViewModel install, string account)
    {
        var sources = new List<SettingsSource>();
        var rows = install.AddonRows.Where(IsSettingsAddon).OrderBy(row => string.Equals(row.AddonId, AddonId, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ToList();
        foreach (var row in rows)
        {
            if (await LoadSchemaAsync(row).ConfigureAwait(true) is { } source)
            {
                sources.Add(source);
            }
        }

        var folders = rows.Select(row => row.Addon.FolderName).ToList();
        var clientInterface = TocFile.InterfaceNumber(install.ClientVersion);
        var settings = await Task.Run(() => new SettingsAccount(
            install.FlavourPath,
            install.Install.AddOnsPath,
            account,
            install.Install.ProductCode,
            AddonSettings.SavedVariableOwners(install.Install.AddOnsPath, folders, clientInterface))).ConfigureAwait(true);
        return (settings, sources);
    }

    // Every addon built from hoobio/HoobiScripts is a Steward or Protected catalogue row; one without a settings page answers 404 and is left out.
    public static bool IsSettingsAddon(AddonRowViewModel row) =>
        row.IsInstalled
        && !row.Addon.IsCurseForge
        && row.Addon.Source is AddonCatalogue.StewardSource or AddonCatalogue.ProtectedSource;

    private async Task<SettingsSource?> LoadSchemaAsync(AddonRowViewModel row)
    {
        var version = row.InstalledVersion!;
        try
        {
            if (await FetchSchema(row.Addon, version, CancellationToken.None).ConfigureAwait(true) is not { } schema)
            {
                return null;
            }

            if (schema.Refusal(row.Addon.FolderName) is { } reason)
            {
                _logger.Warn(null, $"Settings schema for {row.AddonId} {version} refused: {reason}");
                return new SettingsSource(row.AddonId, row.Addon.FolderName, version, null);
            }

            return new SettingsSource(row.AddonId, row.Addon.FolderName, version, schema);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or SessionExpiredException or InvalidOperationException)
        {
            _logger.Warn(null, $"Settings schema for {row.AddonId} {version} could not be loaded: {ex.Message}");
            return new SettingsSource(row.AddonId, row.Addon.FolderName, version, null);
        }
    }
}

public sealed record SettingsImportTarget(WowInstallViewModel Install, string Account, SettingsAccount Settings, IReadOnlyList<SettingsSource> Sources, SettingsImport Preview);

public sealed partial class SettingsImportSession : ObservableObject
{
    private readonly SettingsImportPayload _payload;
    private readonly Func<SettingsImportPayload, WowInstallViewModel, string, Task<SettingsImportTarget>> _preview;
    private readonly ILogger _logger;
    private int _generation;
    private int _accountsLoad;
    private Task _previewing = Task.CompletedTask;

    internal SettingsImportSession(
        SettingsImportPayload payload,
        IReadOnlyList<WowInstallViewModel> installs,
        WowInstallViewModel? selected,
        Func<SettingsImportPayload, WowInstallViewModel, string, Task<SettingsImportTarget>> preview,
        ILogger logger)
    {
        _logger = logger;
        _payload = payload;
        _preview = preview;
        Installs = installs;
        SelectedInstall = selected;
    }

    public bool IsUnbound => _payload.IsUnbound;

    public IReadOnlyList<WowInstallViewModel> Installs { get; }

    public IReadOnlyList<ForeverCopyAccount> Accounts { get; private set; } = [];

    public Task Loading { get; private set; } = Task.CompletedTask;

    public string Target => Current is { } current ? $"{current.Install.Label} · {current.Account}" : "";

    [ObservableProperty]
    public partial WowInstallViewModel? SelectedInstall { get; set; }

    [ObservableProperty]
    public partial ForeverCopyAccount? SelectedAccount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Target))]
    public partial SettingsImportTarget? Current { get; private set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    partial void OnSelectedInstallChanged(WowInstallViewModel? value) => Loading = LoadAccountsAsync(value);

    private async Task LoadAccountsAsync(WowInstallViewModel? value)
    {
        var load = ++_accountsLoad;
        _generation++;
        IsLoading = value is not null;
        Current = null;
        List<ForeverCopyAccount> accounts = [];
        try
        {
            accounts = value is null ? [] : await Task.Run(() => ForeverCopy.Accounts(value.Install)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Warn(ex, $"Could not list the World of Warcraft accounts in {value!.FlavourPath}");
        }

        if (load != _accountsLoad)
        {
            return;
        }

        if (_payload.Account is { } bound && !accounts.Any(account => string.Equals(account.Folder, bound, StringComparison.OrdinalIgnoreCase)))
        {
            accounts.Add(new ForeverCopyAccount(bound, []));
        }

        Accounts = accounts;
        OnPropertyChanged(nameof(Accounts));
        var account = accounts.FirstOrDefault(account => string.Equals(account.Folder, _payload.Account, StringComparison.OrdinalIgnoreCase)) ?? accounts.FirstOrDefault();
        if (account == SelectedAccount)
        {
            Recompute();
        }
        else
        {
            SelectedAccount = account;
        }

        await _previewing.ConfigureAwait(true);
    }

    partial void OnSelectedAccountChanged(ForeverCopyAccount? value) => Recompute();

    private void Recompute()
    {
        var generation = ++_generation;
        var ready = SelectedInstall is not null && SelectedAccount is not null;
        IsLoading = ready;
        Current = null;
        if (SelectedInstall is not { } install || SelectedAccount is not { } account)
        {
            Loading = _previewing = Task.CompletedTask;
            return;
        }

        Loading = _previewing = Run();

        async Task Run()
        {
            try
            {
                var target = await _preview(_payload, install, account.Folder).ConfigureAwait(true);
                if (generation == _generation)
                {
                    Current = target;
                }
            }
            finally
            {
                if (generation == _generation)
                {
                    IsLoading = false;
                }
            }
        }
    }
}
