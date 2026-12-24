using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Steward.App.Services;
using Steward.Core;
using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Steward.App.ViewModels;

public enum GateFailure
{
    None,
    Timeout,
    SessionExpired,
    Unreachable,
    NotAuthorized,
    SignInFailed,
    ClientOutdated,
}

public enum LiveUpdatesState
{
    Hidden,
    Live,
    Reconnecting,
}

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan GuideCheckInterval = TimeSpan.FromHours(3);

    private static readonly TimeSpan StoreCheckInterval = TimeSpan.FromHours(1);

    private static readonly TimeSpan GuildSyncFallbackInterval = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan GuildEventDebounce = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan AccessEventDebounce = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan HealthyStreamLifetime = TimeSpan.FromMinutes(2);

    private static readonly string[] SummaryNames =
    [
        nameof(InstallCount),
        nameof(NoInstallsVisibility),
        nameof(IsAnyRowBusy),
        nameof(InstallsDescription),
        nameof(GuidesVisibility),
        nameof(AddonSettingsVisibility),
        nameof(SelectedGuide),
        nameof(SelectedGuideVisibility),
        nameof(GuidesNotInstalledVisibility),
        nameof(GuidesNotInstalledText),
        nameof(TitleBarPickerVisibility),
        nameof(SyncVisibility),
        nameof(HasSyncFeature),
        nameof(CanPushCharacters),
        nameof(IsProfessionsOnlySync),
    ];

    private readonly ISessionService _sessionService;
    private readonly StewardClient _stewardClient;
    private readonly StewardGuildSyncApi _guildSyncApi;
    private readonly AddonUpdater _addonUpdater;
    private readonly AppUpdater _appUpdater;
    private readonly AppStateStore _stateStore;
    private readonly IReadOnlyList<ManagedAddon> _addons;
    private readonly IReadOnlyDictionary<string, string> _bundledProducts;
    private IReadOnlyDictionary<string, string> _supportedProducts;
    private readonly IReadOnlyDictionary<string, int> _curseForgeVersionTypes;
    private readonly ILogger<MainViewModel> _logger;
    private readonly Dictionary<string, AddonChannelStatus> _status = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyDictionary<string, AddonRelease?>> _releases =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _features = new(StringComparer.Ordinal);
    private readonly HashSet<string> _guildFeatures = new(StringComparer.Ordinal);
    private IReadOnlyList<AdminGuild> _meGuilds = [];
    private IReadOnlyList<ManagedAddon>? _addonCatalogue;

    private UiTimer? _recheckTimer;
    private CancellationTokenSource? _signInCts;
    private string? _guildId;
    private string? _userId;
    private string? _characterRowsGuildId;
    private DateTimeOffset _lastPass;
    private DateTimeOffset _lastGuideCheck;
    private TimeSpan _nextGuideCheckDue = GuideCheckInterval;
    private readonly double _intervalJitter = 1 + Random.Shared.NextDouble() / 5;
    private DateTimeOffset _lastAuthCheck;
    private DateTimeOffset _lastStoreCheck;
    private Task? _storeInstall;
    private readonly WindowsStore _store;
    private readonly IUiPlatform _platform;
    private readonly Lock _progressGate = new();
    private AppUpdatePhase _reportedPhase;
    private long _reportedAt;
    private int _progressGeneration;
    private DateTimeOffset _lastGuildSync;
    private DateTimeOffset _lastDirectorySync;
    private DateTimeOffset _lastBannersSync;
    private DateTimeOffset _clientOutdatedAt;
    private IReadOnlyList<Banner> _allBanners = [];
    private readonly List<BannerViewModel> _localBanners = [];
    private SyncPayload? _lastSync;
    private string? _lastSyncGuild;
    private string? _lastSyncFailure;
    private readonly SemaphoreSlim _syncFileGate = new(1, 1);
    private CancellationTokenSource? _eventsCts;
    private string? _eventsGuildId;
    private bool _eventsUnsupported;
    private bool _startInstallsDiscovered;
    private readonly TaskCompletionSource _installsKnown = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _isEventStreamLive;
    private CancellationTokenSource? _accessEventsCts;
    private bool _accessEventsRunning;
    private bool _isAccessEventStreamLive;
    private bool _accessEventsUnsupported;
    private bool _accessRecheckPending;
    private bool _isAccessRechecking;
    private bool _isGuildPulling;
    private bool _guildPullPending;
    private bool _isBannerRefreshing;
    private bool _bannerRefreshPending;
    private bool _isPushing;
    private bool? _pendingPush;
    private readonly JourneyUploader _journeyUploader;
    private SavedVariablesWatcherSet? _journeyWatchers;
    private bool _isUploadingJourneys;
    private bool _pendingJourneyUpload;
    private bool _isChecking;
    private bool _isAutoApplying;
    private Task<AuthCheckResult>? _actionAuthorization;
    private static readonly TimeSpan AuthorizationReuse = TimeSpan.FromSeconds(30);
    private DateTimeOffset _authorizedAt;
    private Task? _clientsRefresh;
    private int _installsGeneration;
    private int _characterRowsGeneration;
    private bool _rowsChangeQueued;
    private List<object> _shownBanners = [];
    private bool _isLoadingState;
    private bool _isChoosingGuild;
    private bool _guildPromptDeferred;
    private object? _avatarImage;

    public MainViewModel(
        ISessionService sessionService,
        StewardClient stewardClient,
        StewardGuildSyncApi guildSyncApi,
        AddonUpdater addonUpdater,
        AppUpdater appUpdater,
        AppStateStore stateStore,
        IReadOnlyList<ManagedAddon> addons,
        IReadOnlyDictionary<string, string> supportedProducts,
        IReadOnlyDictionary<string, int> curseForgeVersionTypes,
        RestedXpService restedXpService,
        IUiPlatform platform,
        AppDataFolder dataFolder,
        ILogger<MainViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(addons);
        ArgumentNullException.ThrowIfNull(supportedProducts);

        DataFolder = dataFolder.Path;
        _platform = platform;
        _store = new WindowsStore(logger);
        _curseForgeVersionTypes = curseForgeVersionTypes;

        _sessionService = sessionService;
        _stewardClient = stewardClient;
        _guildSyncApi = guildSyncApi;
        _addonUpdater = addonUpdater;
        _appUpdater = appUpdater;
        _stateStore = stateStore;
        LastAppUpdateCheck = stateStore.Load().AppUpdateCheck;
        _addons = addons;
        _bundledProducts = supportedProducts;
        _supportedProducts = supportedProducts;
        _logger = logger;
        _journeyUploader = new JourneyUploader(stewardClient, stateStore);
        Installs.CollectionChanged += (_, _) =>
        {
            RenumberInstalls();
            SyncJourneyWatchers();
        };

        var state = stateStore.Load();
        _addonCatalogue = state.AddonCatalogue?.Select(addon => addon.ToManagedAddon()).ToList();
        ApplyProducts(state.ProductOverrides ?? []);
        _isLoadingState = true;
        MinimizeToTray = state.MinimizeToTray;
        CloseToTray = state.CloseToTray;
        CurseForgeEnabled = state.CurseForgeEnabled;
        RestedXpEnabled = state.RestedXpEnabled;
        AutoUpdateIndex = AppStateStore.ParseAutoUpdate(state.AutoUpdate) switch
        {
            AutoUpdateMode.Always => 0,
            AutoUpdateMode.Never => 2,
            _ => 1,
        };
        StartWithWindows = !AppInfo.IsPackaged && StartupRegistration.IsEnabled();
        _isLoadingState = false;

        RestedXp = new RestedXpViewModel(restedXpService, () => HasGuidesFeature, platform, logger);
        RestedXp.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(RestedXpViewModel.IsSignedIn) or nameof(RestedXpViewModel.HasSignedInBefore))
            {
                SyncRestedXpRows();
                OnPropertyChanged(nameof(GuidesVisibility));
            }
        };
        RestedXp.Guides.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(SelectedGuide));
            OnPropertyChanged(nameof(SelectedGuideVisibility));
            OnPropertyChanged(nameof(GuidesNotInstalledVisibility));
        };

        Sync = new SyncViewModel(this, logger)
        {
            StateChanged = () => OnPropertyChanged(nameof(SyncBadgeVisibility)),
        };
        AddonSettings = new AddonSettingsViewModel(this, addonUpdater, platform, logger);
        SavedVariablesChanged = Sync.ReloadAsync;
        AfterStewardInstalled = install => Sync.WriteGeneratedFileAsync(install);
        ShellOpen.Failed += OnShellOpenFailed;
        UpdateCountdown();
    }

    private void OnShellOpenFailed(string target, string failure) => RunOnUi(() =>
    {
        if (target == PendingSignInUrl)
        {
            _logger.Warn(null, $"Sign-in browser launch failed for {LogRedactor.PathOnly(target)}: {failure}");
            BrowserOpenFailed = true;
            return;
        }

        var shown = Uri.TryCreate(target, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) ? LogRedactor.PathOnly(target) : target;
        _logger.Warn(null, $"Could not open {shown}: {failure}");
        StatusMessage = $"Could not open {shown}: {failure}.{(_updateHint is { } hint && hint.Target == target ? $" {hint.Hint}" : "")}";
    });

    public SyncViewModel Sync { get; }

    public AddonSettingsViewModel AddonSettings { get; }

    public RestedXpViewModel RestedXp { get; }

    public ObservableCollection<WowInstallViewModel> Installs { get; } = [];

    public ObservableCollection<AddonChannelViewModel> AddonChannels { get; } = [];

    public ObservableCollection<GuildOptionViewModel> Guilds { get; } = [];

    public IUiPlatform Platform => _platform;

    public nint OwnerWindowHandle => _platform.OwnerWindowHandle;

    public Action? NavigateToAddons { get; set; }

    public Action<string>? NavigateToPageTag { get; set; }

    public Action? ShowRestedXpSignIn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GuidesVisibility))]
    public partial bool IsGuidesPreview { get; set; }

    public bool IsScreenshot { get; set; }

    public Action? QuitRequested { get; set; }

    public Action? BackgroundPassCompleted { get; set; }

    public Func<Task>? SavedVariablesChanged { get; set; }

    public Func<WowInstall, Task>? AfterStewardInstalled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccountAutomationName))]
    public partial string? UserName { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusMessageIsOpen), nameof(GateAppUpdateMessage))]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    public partial string? Toast { get; set; }

    private UiTimer? _toastTimer;

    public void ShowToast(string message)
    {
        Toast = message;
        _toastTimer ??= CreateToastTimer();
        _toastTimer.Start();
    }

    private UiTimer CreateToastTimer()
    {
        var timer = _platform.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(6);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => Toast = null;
        return timer;
    }

    [ObservableProperty]
    public partial bool IsAuthorized { get; set; }

    [ObservableProperty]
    public partial bool IsGlobalAdmin { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoInstallsVisibility))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CheckedText), nameof(CheckedStaleVisibility))]
    public partial string LastCheckedRelative { get; set; } = "not checked yet";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GateVisibility), nameof(ShellChromeVisibility))]
    public partial bool IsSignedIn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GateVisibility))]
    public partial bool IsSessionChecked { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GateHeading), nameof(CancelSignInVisibility))]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    public partial bool IsSigningIn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingSignInVisibility))]
    [NotifyCanExecuteChangedFor(nameof(OpenBrowserAgainCommand), nameof(CopyLinkCommand))]
    public partial string? PendingSignInUrl { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BrowserOpenFailedVisibility))]
    public partial bool BrowserOpenFailed { get; set; }

    [ObservableProperty]
    public partial string? CopyLinkStatus { get; set; }

    [ObservableProperty]
    public partial string? SignInError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TimeoutVisibility), nameof(SessionExpiredVisibility), nameof(UnreachableVisibility), nameof(NotAuthorizedVisibility), nameof(SignInFailedVisibility), nameof(IsApiReachable), nameof(StatusActionVisibility), nameof(StatusActionLabel), nameof(ClientOutdatedVisibility), nameof(UpdateAllEnabled), nameof(GateAppUpdateMessage))]
    [NotifyCanExecuteChangedFor(nameof(UpdateAllCommand), nameof(UpdateAllInstallsCommand))]
    public partial GateFailure Failure { get; set; }

    [ObservableProperty]
    public partial bool MinimizeToTray { get; set; }

    [ObservableProperty]
    public partial bool CloseToTray { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCurseForgeEnabled))]
    public partial bool CurseForgeEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGuidesFeature), nameof(GuidesVisibility))]
    public partial bool RestedXpEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LiveUpdatesLiveVisibility), nameof(LiveUpdatesReconnectingVisibility), nameof(LiveUpdatesTooltip), nameof(AccountAutomationName))]
    public partial LiveUpdatesState LiveUpdatesState { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleBarPickerVisibility))]
    public partial bool IsSettingsShown { get; set; }

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    [ObservableProperty]
    public partial bool CanStartWithWindows { get; set; } = AppInfo.IsGitHubRelease;

    [ObservableProperty]
    public partial string StartWithWindowsDescription { get; set; } = !AppInfo.IsGitHubRelease
        ? "Only available in a released build"
        : OperatingSystem.IsWindows() ? "Starts Steward in the tray when you sign in to Windows"
        : OperatingSystem.IsMacOS() ? "Starts Steward in the menu bar when you log in"
        : "Starts Steward in the tray when you sign in";

#pragma warning disable CA1822 // bound through a ViewModel instance
    public string StartWithWindowsHeader => OperatingSystem.IsWindows() ? "Start with Windows" : "Start on login";
#pragma warning restore CA1822

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoUpdateDescription))]
    public partial int AutoUpdateIndex { get; set; }

    public string AutoUpdateDescription => AutoUpdateIndex switch
    {
        0 => "Updates install as soon as they're available, even while the game is running",
        2 => "Nothing installs automatically; use the row button or Update all",
        _ => "Updates wait until the game client isn't running",
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RoleLabel))]
    public partial string? Role { get; set; }

    [ObservableProperty]
    public partial GuildOptionViewModel? SelectedGuild { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UserHandleVisibility))]
    public partial string? UserHandle { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AvatarImage))]
    public partial Uri? AvatarUri { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppUpdateVisibility), nameof(AppUpdateTitle), nameof(AppUpdateChangelogUri), nameof(AboutDescription), nameof(AboutActionLabel))]
    [NotifyCanExecuteChangedFor(nameof(InstallAppUpdateCommand))]
    public partial AddonRelease? AppUpdate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AboutDescription), nameof(AboutActionLabel))]
    public partial bool IsCheckingAppUpdate { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AboutDescription))]
    public partial AppUpdateCheck? LastAppUpdateCheck { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppUpdateVisibility), nameof(AppUpdateIdleVisibility), nameof(AppUpdateProgressVisibility), nameof(IsAppUpdateInProgress), nameof(AppUpdateActionLabel), nameof(AboutDescription), nameof(AboutActionLabel), nameof(GateAppUpdateMessage))]
    [NotifyCanExecuteChangedFor(nameof(InstallAppUpdateCommand), nameof(CheckOrInstallAppUpdateCommand))]
    public partial StoreUpdateProgress AppUpdateProgress { get; set; } = StoreUpdateProgress.None;

    public bool IsAppUpdateInProgress => AppUpdateProgress.IsActive;

    public bool AppUpdateVisibility => AppUpdate is not null || IsAppUpdateInProgress;

    public bool AppUpdateIdleVisibility => !IsAppUpdateInProgress;

    public bool AppUpdateProgressVisibility => IsAppUpdateInProgress;

    public string GateAppUpdateMessage => IsAppUpdateInProgress ? AppUpdateProgress.Text
        : Failure == GateFailure.ClientOutdated ? string.Empty
        : StatusMessage ?? string.Empty;

    public string AppUpdateTitle => AppInfo.UpdateSource == AppUpdateSource.Store
        ? "A Steward update is available in the Microsoft Store"
        : $"Steward {AppUpdate?.Version.TrimStart('v', 'V')} is available";

    public string AppUpdateActionLabel => IsAppUpdateInProgress ? "Installing…" : InstallUpdateLabel;

    private static string InstallUpdateLabel => AppInfo.UpdateSource == AppUpdateSource.ReleasePage && !InstallsReleaseInApp ? "Open release page" : "Install update";

    public Uri? AppUpdateChangelogUri => AppUpdate is null ? null
        : new Uri(AppInfo.UpdateSource == AppUpdateSource.Store
            ? "https://github.com/hoobio/steward-companion/releases/latest"
            : AppUpdate.Website ?? $"https://github.com/hoobio/steward-companion/releases/tag/{Uri.EscapeDataString(AppUpdate.Version)}");

#pragma warning disable CA1822 // x:Bind resolves these through a ViewModel instance
    public bool CheckForUpdatesVisibility => AppInfo.IsGitHubRelease;
#pragma warning restore CA1822

    public string AboutActionLabel => IsAppUpdateInProgress ? "Installing…" : IsCheckingAppUpdate ? "Checking" : AppUpdate is null ? "Check for updates" : InstallUpdateLabel;

    private IReadOnlyList<string> VisibleChannels => IsGlobalAdmin ? AddonChannelStatus.Ordered : ["release", "pre-release"];

    public bool HasGuidesFeature => RestedXpEnabled && RestedXpSettingVisibility;

    public bool RestedXpSettingVisibility => _features.Contains(StewardClient.GuidesFeature);

    public bool HasAddonsFeature => _features.Contains(StewardClient.AddonsFeature);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(JourneyRowVisibility))]
    [NotifyPropertyChangedFor(nameof(JourneyErrorVisibility))]
    [NotifyPropertyChangedFor(nameof(JourneyOkVisibility))]
    public partial string? JourneyError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(JourneyRowVisibility))]
    [NotifyPropertyChangedFor(nameof(JourneyOkVisibility))]
    public partial string? JourneyCount { get; set; }

    public bool JourneyRowVisibility => JourneyError is not null || JourneyCount is not null;

    public bool JourneyErrorVisibility => JourneyError is not null;

    public bool JourneyOkVisibility => JourneyError is null && JourneyCount is not null;

    public bool IsCurseForgeEnabled => CurseForgeEnabled && HasAddonsFeature;

    public bool CurseForgeSettingVisibility => HasAddonsFeature;

    public bool HasStewardFeature => _guildFeatures.Contains(StewardClient.StewardFeature);

    public bool HasSyncFeature => _guildFeatures.Contains(StewardClient.SyncFeature);

    public bool HasRosterFeature => _guildFeatures.Contains(StewardClient.RosterFeature);

    public bool HasProfessionsFeature => _guildFeatures.Contains(StewardClient.ProfessionsFeature);

    public SyncDirectory? LastDirectory => _lastSync?.Directory;

    public string? UserId => _userId;

    public bool IsProfessionsOnlySync => HasSyncFeature && !HasStewardFeature;

    private IReadOnlyList<ManagedAddon> VisibleAddons() =>
        [.. AddonCatalogue.Visible(_addonCatalogue, _addons, _features).Where(addon => (IsCurseForgeEnabled || !addon.IsCurseForge) && !(IsScreenshot && IsScreenshotHidden(addon)))];

    private static bool IsScreenshotHidden(ManagedAddon addon) =>
        string.Equals(addon.Id, ScreenshotPreview.HiddenAddonId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(addon.Parent, ScreenshotPreview.HiddenAddonId, StringComparison.OrdinalIgnoreCase);

    private bool IsAdminFor(string addonId) =>
        Failure != GateFailure.ClientOutdated
        && (IsAuthorized || (IsSignedIn && Failure == GateFailure.Unreachable && AddonCatalogue.UpdatesWhileUnreachable(_addonCatalogue, addonId)));

    private bool SetAddonCatalogue(IReadOnlyList<CatalogueAddon>? catalogue)
    {
        _addonCatalogue = catalogue?.Select(addon => addon.ToManagedAddon()).ToList();
        var state = _stateStore.Load();
        if (AddonCatalogue.Same(state.AddonCatalogue, catalogue))
        {
            return false;
        }

        _stateStore.Update(current => current with { AddonCatalogue = catalogue?.ToList() });
        return true;
    }

    public int InstallCount => Installs.Count;

    public bool IsAnyRowBusy => Installs.Any(install => install.AddonRows.Any(row => row.IsBusy));

    public bool NoInstallsVisibility => Installs.Count == 0 && !IsBusy;

    public bool StatusMessageIsOpen => !string.IsNullOrEmpty(StatusMessage);

    public bool GateVisibility => IsSessionChecked && !IsSignedIn;

    public bool ShellChromeVisibility => IsSignedIn;

    public bool SyncBadgeVisibility => Sync.HasWaiting;

    public bool GuidesVisibility => IsGuidesPreview
        || (HasGuidesFeature && (RestedXp.IsSignedIn || RestedXp.HasSignedInBefore) && Installs.Any(HasRestedXp));

    public bool AddonSettingsVisibility => SelectedInstall is { } install && install.AddonRows.Any(row =>
        string.Equals(row.AddonId, AddonSettingsViewModel.AddonId, StringComparison.OrdinalIgnoreCase)
        && row.State is not (AddonRowState.Missing or AddonRowState.NoReleases));

    public bool IsForeverSelected => SelectedInstall is null || ForeverLaunch.IsForever(SelectedInstall.Install.ProductCode);

    private static bool HasRestedXp(WowInstallViewModel install) => install.AddonRows.Any(row =>
        string.Equals(row.AddonId, RestedXpViewModel.AddonId, StringComparison.OrdinalIgnoreCase)
        && row.State is not (AddonRowState.Missing or AddonRowState.NoReleases));

    public RestedXpInstallViewModel? SelectedGuide => RestedXp.IsPreview
        ? RestedXp.Guides.FirstOrDefault()
        : SelectedInstall is { } install && HasRestedXp(install)
            ? RestedXp.Guides.FirstOrDefault(guide => string.Equals(guide.FlavourPath, install.FlavourPath, StringComparison.OrdinalIgnoreCase))
            : null;

    public bool SelectedGuideVisibility => SelectedGuide is not null;

    public bool GuidesNotInstalledVisibility => SelectedGuide is null && SelectedInstall is not null;

    public string GuidesNotInstalledText => $"RestedXP Guides is not installed on {SelectedInstall?.Label}.";

    public bool TitleBarPickerVisibility => SelectedInstall is not null;

    public bool SyncVisibility => IsForeverSelected && (HasStewardFeature || CanPushCharacters);

    public bool CanPushCharacters => CharacterPushTargets().Count > 0;

    public ObservableCollection<CharacterSyncRowViewModel> CharacterSyncRows { get; } = [];

    public ObservableCollection<BannerViewModel> Banners { get; } = [];

    public bool TimeoutVisibility => Failure == GateFailure.Timeout;

    public bool SessionExpiredVisibility => Failure == GateFailure.SessionExpired;

    public bool UnreachableVisibility => Failure == GateFailure.Unreachable;

    public bool NotAuthorizedVisibility => Failure == GateFailure.NotAuthorized;

    public bool SignInFailedVisibility => Failure == GateFailure.SignInFailed;

    public bool IsApiReachable => Failure != GateFailure.Unreachable;

    public bool LiveUpdatesLiveVisibility => LiveUpdatesState == LiveUpdatesState.Live;

    public bool LiveUpdatesReconnectingVisibility => LiveUpdatesState == LiveUpdatesState.Reconnecting;

    public string? LiveUpdatesTooltip => LiveUpdatesState switch
    {
        LiveUpdatesState.Reconnecting => "Reconnecting to api.hoobi.io; changes still arrive on the next check",
        LiveUpdatesState.Live => "Connected to api.hoobi.io via SSE. Changes to guild data arrive instantly.",
        _ => null,
    };

    public string? AccountAutomationName => string.Join(", ", new[] { UserName, LiveUpdatesTooltip }.Where(part => !string.IsNullOrEmpty(part))) is { Length: > 0 } name ? name : null;

    public bool StatusActionVisibility => HasApiRetry || Failure is GateFailure.Unreachable or GateFailure.ClientOutdated;

    public string StatusActionLabel => Failure == GateFailure.ClientOutdated ? "Update Steward" : "Retry";

    public bool ClientOutdatedVisibility => Failure == GateFailure.ClientOutdated;

    public bool CancelSignInVisibility => IsSigningIn;

    public bool PendingSignInVisibility => PendingSignInUrl is not null;

    public bool BrowserOpenFailedVisibility => BrowserOpenFailed;

    public object? AvatarImage => _avatarImage;

    public string GateHeading => IsSigningIn ? "Waiting for Discord" : "Sign in to Steward";

    public bool UserHandleVisibility => !string.IsNullOrEmpty(UserHandle);

    public bool GuildPickerVisibility => Guilds.Count > 0;

    public bool HasGuildChoice => Guilds.Count > 1;

    public bool GuildChevronVisibility => HasGuildChoice;

    public Func<IReadOnlyList<GuildOptionViewModel>, GuildOptionViewModel, Task<GuildOptionViewModel?>>? ChooseGuild { get; set; }

    public string RoleLabel => Role switch
    {
        "global" => "Global admin",
        "admin" => "Admin",
        _ => "Member",
    };

    public static string InstalledVersion { get; } =
        AppInfo.EntryAssembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion is { Length: > 0 } informational
            ? informational.Split('+', 2)[0]
            : AppInfo.EntryAssembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public static string Channel => !AppInfo.IsGitHubRelease ? "dev" : AppInfo.IsPackaged ? "store" : AppInfo.BuildName;

    private static string DisplayedVersion => AppInfo.StoreDisplayVersion ?? InstalledVersion;

    public string VersionLabel { get; } = $"Steward {DisplayedVersion}{AppInfo.BuildSuffix}";

    public string InstallsDescription => $"{InstallCount} found, read from .flavor.info and .build.info";

    public string DataFolder { get; }

    public string LogFolder => Path.Combine(DataFolder, "logs");

    public string StatePath => Path.Combine(DataFolder, "state.json");

    public string AboutDescription =>
        $"{VersionLabel}\n{AppUpdateStatus}";

    private string AppUpdateStatus => AppInfo.BuildName switch
    {
        _ when IsAppUpdateInProgress => AppUpdateProgress.Text,
        "debug" => "Debug build, not updated automatically",
        "dev" => "Development build, rebuilt on every push",
        _ when AppUpdate is not null => "An update is available",
        _ when IsCheckingAppUpdate => "Checking for updates",
        _ when LastAppUpdateCheck is { } check && check.Version == DisplayedVersion =>
            check.UpdateAvailable ? "An update is available" : "Up to date",
        _ => "Not checked for updates yet",
    };

    public bool IsDisposed { get; private set; }

    public void Dispose()
    {
        IsDisposed = true;
        ShellOpen.Failed -= OnShellOpenFailed;
        _recheckTimer?.Stop();
        _eventsCts?.Cancel();
        _eventsCts?.Dispose();
        _accessEventsCts?.Cancel();
        _accessEventsCts?.Dispose();
        _signInCts?.Dispose();
        _signInCts = null;
        _store.Dispose();

        DisposeInstalls();
        RestedXp.Dispose();
        Sync.Dispose();
        _journeyWatchers?.Dispose();
    }

    private void DisposeInstalls()
    {
        foreach (var install in Installs)
        {
            install.RowsChanged -= OnInstallRowsChanged;
            install.Dispose();
        }

        Installs.Clear();
        SelectedInstall = null;
        SyncGuideInstalls();
    }

    private void SyncGuideInstalls()
    {
        RestedXp.SetInstalls(PresentInstalls);
        SyncRestedXpRows();
    }

    private void SyncRestedXpRows()
    {
        foreach (var row in Installs.SelectMany(install => install.AddonRows)
            .Where(row => string.Equals(row.AddonId, RestedXpViewModel.AddonId, StringComparison.OrdinalIgnoreCase)))
        {
            row.RestedXpSignInRequested = () => ShowRestedXpSignIn?.Invoke();
            row.NeedsRestedXpSignIn = !RestedXp.IsSignedIn;
            row.HasGuidesFeature = HasGuidesFeature;
        }

        foreach (var install in Installs)
        {
            var allowed = RestedXpEnabled && RestedXp.IsSignedIn && HasRestedXp(install);
            foreach (var row in install.AddonRows.Where(row => string.Equals(row.AddonId, StewardGuidesAddon.AddonId, StringComparison.OrdinalIgnoreCase)))
            {
                row.IsInstallGated = !allowed;
            }
        }
    }

    private async Task CheckGuidesAsync()
    {
        if (!HasGuidesFeature)
        {
            return;
        }

        _lastGuideCheck = DateTimeOffset.Now;
        _nextGuideCheckDue = GuideCheckInterval + TimeSpan.FromMinutes(Random.Shared.NextDouble() * 30);
        await RestedXp.CheckAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        IsSignedIn = await Task.Run(_sessionService.TryRestoreSession).ConfigureAwait(true);
        IsSessionChecked = true;
        try
        {
            await RemoveLostAccessAddonsAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Removing addons after access ended failed");
        }

        if (IsSignedIn)
        {
            try
            {
                await DiscoverStartInstallsAsync().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Install discovery before the startup checks failed; the startup pass tries again");
                ResetInstalls();
            }
        }
        else
        {
            _installsKnown.TrySetResult();
        }

        if (AppInfo.IsPackaged)
        {
            await SetStartupTaskAsync(enable: AppInfo.IsGitHubRelease ? null : false).ConfigureAwait(true);
        }

        _lastBannersSync = DateTimeOffset.Now;
        await SyncBannersAsync().ConfigureAwait(true);

        if (!IsSignedIn)
        {
            SetAddonCatalogue(null);
            if (AppInfo.UpdateSource == AppUpdateSource.ReleasePage)
            {
                await CheckAppUpdateAsync().ConfigureAwait(true);
            }

            return;
        }

        await LoadAsync(CancellationToken.None);
    }

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private async Task SignInAsync()
    {
        Failure = GateFailure.None;
        BrowserOpenFailed = false;
        IsSigningIn = true;
        _signInCts = new CancellationTokenSource();
        try
        {
            await _sessionService.SignInAsync(new Progress<string>(OpenSignInUrl), _signInCts.Token);
            IsSignedIn = true;
            AccessRemovedNotice = null;
            await LoadAsync(CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            _logger.Info("Sign-in cancelled");
        }
        catch (TimeoutException ex)
        {
            _logger.Warn(ex, "Sign-in timed out");
            Failure = GateFailure.Timeout;
        }
        catch (ClientOutdatedException ex)
        {
            EnterClientOutdated(ex.Message);
        }
        catch (SignInRefusedException ex)
        {
            SignInError = ex.Message;
            Failure = GateFailure.SignInFailed;
        }
        catch (HttpRequestException ex)
        {
            _logger.Warn(ex, "Sign-in failed, Steward API unreachable");
            Failure = GateFailure.Unreachable;
        }
        catch (Exception ex) when (!IsSignedIn)
        {
            _logger.Warn(ex, "Sign-in failed");
            SignInError = $"Sign-in failed: {ex.Message}";
            Failure = GateFailure.SignInFailed;
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Sign-in succeeded but the follow-up load failed");
            StatusMessage = ex.Message;
        }
        finally
        {
            PendingSignInUrl = null;
            IsSigningIn = false;
            _signInCts.Dispose();
            _signInCts = null;
        }
    }

    private bool CanSignIn() => !IsSigningIn;

    [RelayCommand]
    private void CancelSignIn() => _signInCts?.Cancel();

    private void OpenSignInUrl(string url)
    {
        PendingSignInUrl = url;
        OpenBrowserAgain();
    }

    [RelayCommand(CanExecute = nameof(HasPendingSignInUrl))]
    private void OpenBrowserAgain() =>
        BrowserOpenFailed = PendingSignInUrl is { } url && !_sessionService.TryOpenBrowser(url);

    [RelayCommand(CanExecute = nameof(HasPendingSignInUrl))]
    private async Task CopyLinkAsync()
    {
        if (PendingSignInUrl is not { } url)
        {
            return;
        }

        _platform.SetClipboardText(url);

        CopyLinkStatus = "Link copied";
        await Task.Delay(TimeSpan.FromSeconds(2));
        CopyLinkStatus = null;
    }

    private bool HasPendingSignInUrl() => PendingSignInUrl is not null;

    [RelayCommand]
    private void SignOut()
    {
        SignOutTo(GateFailure.None);
        RecomputeSummary();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        try
        {
            if (await RecheckAuthorizationAsync(cancellationToken).ConfigureAwait(true)
                is AuthCheckResult.SessionExpired or AuthCheckResult.NotAuthorized)
            {
                return;
            }

            await DiscoverStartInstallsAsync().ConfigureAwait(true);
            await CheckAsync(background: false, cancellationToken).ConfigureAwait(true);
            EnsureInGameIcons();
            await PushCharacterSyncAsync().ConfigureAwait(true);
            _lastDirectorySync = DateTimeOffset.Now;
            await SyncFileAsync().ConfigureAwait(true);
            await CheckAppUpdateAsync(forceStoreScan: true).ConfigureAwait(true);
            await CheckGuidesAsync().ConfigureAwait(true);

            StartRecheckTimer();
        }
        catch (Exception ex)
        {
            ReportFailure(ex, "startup", async () =>
            {
                await RefreshAsync().ConfigureAwait(true);
                StartRecheckTimer();
                return true;
            });
        }
        finally
        {
            IsBusy = false;
            RecomputeSummary();
        }
    }

    internal Task InstallsKnown => _installsKnown.Task;

    // A restored session discovers before the startup network checks, so a steward:// import does not wait on them.
    private async Task DiscoverStartInstallsAsync()
    {
        if (_startInstallsDiscovered)
        {
            return;
        }

        _startInstallsDiscovered = true;
        var generation = _installsGeneration;
        await ((Task)Task.Run(() => BattleNetExe.Value)).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        await DetectMissingInstallsAsync().ConfigureAwait(true);
        var state = _stateStore.Load();
        var discovered = await DiscoverInstallsAsync(state).ConfigureAwait(true);
        if (generation != _installsGeneration || IsDisposed)
        {
            _installsKnown.TrySetResult();
            return;
        }

        var seen = new HashSet<string>(Installs.Select(install => install.FlavourPath), StringComparer.OrdinalIgnoreCase);
        foreach (var install in discovered)
        {
            if (seen.Add(install.FlavourPath))
            {
                AddInstall(install, state.AddedInstalls.Contains(install.FlavourPath, StringComparer.OrdinalIgnoreCase));
            }
        }

        EnsureSelection();
        ShowMissingInstallBanners();
        _installsKnown.TrySetResult();
        await ApplyForeverBannersAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task BrowseAsync()
    {
        if (await PickFolderAsync().ConfigureAwait(true) is not { } path)
        {
            return;
        }

        var products = _supportedProducts;
        var state = _stateStore.Load();
        var (detected, chosen) = await Task.Run(() => (
            WowInstalls.FromFlavourPath(path, products),
            WowInstalls.FromFlavourPath(path, products, state.InstallProducts))).ConfigureAwait(true);
        if (Installs.FirstOrDefault(existing => string.Equals(existing.FlavourPath, detected?.FlavourPath, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            SelectedInstall = known;
            return;
        }

        if (ValidateInstall(path, detected, editing: null) is { } error)
        {
            StatusMessage = error;
            return;
        }

        if (chosen is not { } install)
        {
            return;
        }

        if (!state.AddedInstalls.Contains(install.FlavourPath, StringComparer.OrdinalIgnoreCase))
        {
            _stateStore.Update(current =>
            {
                current.AddedInstalls.Add(install.FlavourPath);
                return current;
            });
        }

        var viewModel = AddInstall(install, isAddedByUser: true);
        viewModel.ApplyStatus(_status, background: false);
        SelectedInstall = viewModel;
        RecomputeSummary();
    }

    [RelayCommand]
    private async Task RescanAsync()
    {
        var generation = _installsGeneration;
        await DropVanishedInstallsAsync().ConfigureAwait(true);
        foreach (var install in Installs)
        {
            _ = install.RescanLocalAsync();
        }

        var known = Installs.Select(install => install.FlavourPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var discovered = await DiscoverInstallsAsync(_stateStore.Load()).ConfigureAwait(true);
        if (generation != _installsGeneration || IsDisposed)
        {
            return;
        }

        var state = _stateStore.Load();
        foreach (var install in discovered)
        {
            if (known.Contains(install.FlavourPath)
                || Installs.Any(existing => string.Equals(existing.FlavourPath, install.FlavourPath, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            AddInstall(install, state.AddedInstalls.Contains(install.FlavourPath, StringComparer.OrdinalIgnoreCase)).ApplyStatus(_status, background: false);
        }

        EnsureSelection();
        RecomputeSummary();
        await ApplyForeverBannersAsync().ConfigureAwait(true);
    }

    private void EnsureInGameIcons()
    {
        foreach (var row in Installs.SelectMany(install => install.AddonRows))
        {
            row.EnsureInGameIconAsync().LogFailures(_logger, $"In-game icon for {row.AddonId}");
        }
    }

    private void RemoveInstall(string flavourPath)
    {
        if (Installs.FirstOrDefault(install => string.Equals(install.FlavourPath, flavourPath, StringComparison.OrdinalIgnoreCase)) is { } installed)
        {
            DetachInstall(installed);
        }

        _stateStore.Update(state => AppStateStore.RemoveInstall(state, flavourPath));
        _missingInstalls.Remove(flavourPath);
        SyncCharacterSyncRows();
        EnsureSelection();
        ShowMissingInstallBanners();
        RecomputeSummary();
    }

    private void DetachInstall(WowInstallViewModel install)
    {
        Installs.Remove(install);
        install.RowsChanged -= OnInstallRowsChanged;
        install.Dispose();
        RebuildAddonChannels();
        SyncGuideInstalls();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            _lastBannersSync = DateTimeOffset.Now;
            await SyncBannersAsync().ConfigureAwait(true);

            if (await RecheckAuthorizationAsync(CancellationToken.None).ConfigureAwait(true)
                is AuthCheckResult.SessionExpired or AuthCheckResult.NotAuthorized)
            {
                return;
            }

            await ApplyMissingInstallsAsync().ConfigureAwait(true);
            await ApplyForeverBannersAsync().ConfigureAwait(true);
            foreach (var install in Installs)
            {
                _ = install.RescanLocalAsync();
            }

            await CheckAsync(background: false, CancellationToken.None, noCache: true).ConfigureAwait(true);
            EnsureInGameIcons();
            await PushCharacterSyncAsync().ConfigureAwait(true);
            _lastDirectorySync = DateTimeOffset.Now;
            await SyncFileAsync().ConfigureAwait(true);
            await CheckAppUpdateAsync().ConfigureAwait(true);
            await CheckGuidesAsync().ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
            RecomputeSummary();
        }
    }

    private async Task CheckAppUpdateAsync(bool forceStoreScan = false, bool scanAllApps = false)
    {
        if (forceStoreScan && OperatingSystem.IsWindows() && AppInfo.UpdateSource is AppUpdateSource.None or AppUpdateSource.Store)
        {
            await ForceStoreScanAsync(scanAllApps).ConfigureAwait(true);
        }

        AppUpdate = AppInfo.UpdateSource switch
        {
            AppUpdateSource.Store => await CheckStoreUpdateAsync().ConfigureAwait(true),
            AppUpdateSource.Msi => await CheckMsiUpdateAsync().ConfigureAwait(true),
            AppUpdateSource.ReleasePage => await CheckReleaseUpdateAsync().ConfigureAwait(true),
            _ => null,
        };
    }

    internal bool ScansStore { get; set; } = true;

    private Task ForceStoreScanAsync(bool scanAllApps = false) =>
        ScansStore ? _store.ScanForUpdatesAsync(_appUpdater.StoreProductId, scanAllApps, OwnerWindowHandle) : Task.CompletedTask;

    private async Task<AddonRelease?> CheckMsiUpdateAsync()
    {
        _lastStoreCheck = DateTimeOffset.Now;
        try
        {
            var release = await _appUpdater.CheckMsiAsync(InstalledVersion, CancellationToken.None).ConfigureAwait(true);
            _logger.Info(release is null ? $"{UpdateCheckLabel}: up to date" : $"{UpdateCheckLabel}: {release.Version} available");
            LastAppUpdateCheck = new AppUpdateCheck(DisplayedVersion, release is not null, DateTimeOffset.Now);
            _stateStore.Update(state => state with { AppUpdateCheck = LastAppUpdateCheck });
            return release;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.Warn(ex, $"{UpdateCheckLabel} failed");
            if (IsCheckingAppUpdate)
            {
                StatusMessage = $"Could not check for a Steward update: {ex.Message}";
            }

            return AppUpdate;
        }
    }

    private const string UpdateCheckLabel = "MSI update check";

    private async Task InstallMsiUpdateAsync(AddonRelease release)
    {
        if (IsAnyRowBusy)
        {
            StatusMessage = "Steward can update once the addon updates in progress finish.";
            return;
        }

        _logger.Info($"MSI update: downloading {release.Version}");
        var total = (ulong)Math.Max(release.Size, 0);
        SetStoreProgress(StoreUpdateProgress.From(AppUpdatePhase.Downloading, 0, 0, total));
        try
        {
            var progress = new Progress<double>(fraction =>
            {
                if (IsAppUpdateInProgress)
                {
                    ReportStoreProgress(StoreUpdateProgress.From(AppUpdatePhase.Downloading, fraction * StoreUpdateProgress.DownloadShare, (ulong)(fraction * total), total));
                }
            });
            var msiPath = await _appUpdater.DownloadMsiAsync(release, progress, CancellationToken.None).ConfigureAwait(true);
            FinishStoreProgress("downloading the MSI", completed: true);
            AppUpdater.InstallMsiAfterExit(msiPath, Path.Combine(DataFolder, "update.log"));
            QuitRequested?.Invoke();
        }
        catch (UpdateVerificationException ex)
        {
            _logger.Warn(ex, "MSI update refused: could not be verified");
            FinishStoreProgress("with an error", completed: false);
            StatusMessage = $"The Steward update could not be verified: {ex.Message}";
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or TaskCanceledException or Win32Exception)
        {
            _logger.Warn(ex, "MSI update install failed");
            FinishStoreProgress("with an error", completed: false);
            StatusMessage = $"Could not install the Steward update: {ex.Message}";
        }
    }

    private async Task<AddonRelease?> CheckStoreUpdateAsync()
    {
        _lastStoreCheck = DateTimeOffset.Now;
        try
        {
            if (await _store.CheckUpdatesAsync(OwnerWindowHandle).ConfigureAwait(true) is not { } check)
            {
                return null;
            }

            _logger.Info($"Store update check: {check.Count} update(s) available");
            LastAppUpdateCheck = new AppUpdateCheck(DisplayedVersion, check.Count > 0, DateTimeOffset.Now);
            _stateStore.Update(state => state with { AppUpdateCheck = LastAppUpdateCheck });
            if (check.Count > 0 && check.CanSilentlyInstall && !IsAnyRowBusy
                && _storeInstall is not { IsCompleted: false })
            {
                _storeInstall = TrySilentInstallAsync();
            }

            if (_storeInstall is not { IsCompleted: false })
            {
                WatchStoreQueueAsync().LogFailures(_logger, "Watching the Store queue");
            }

            return check.Count == 0 ? null : new AddonRelease(string.Empty, _appUpdater.StoreListingUri.OriginalString, string.Empty, 0, DateTimeOffset.Now);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Store update check failed");
            StatusMessage = $"Could not check the Microsoft Store for an update: {ex.Message}";
            return null;
        }
    }

    private async Task TrySilentInstallAsync()
    {
        try
        {
            WindowsStore.RegisterRestartForStoreUpdate(OwnerWindowHandle);
            _logger.Info("Store silent update install starting");
            SetStoreProgress(StoreUpdateProgress.From(AppUpdatePhase.Pending, 0, 0, 0));
            var result = await _store.InstallAsync(silently: true, ReportStoreProgress).ConfigureAwait(true);
            FinishStoreProgress(result.State, result.Completed);
            if (!result.Completed && !result.Canceled)
            {
                StatusMessage = $"Could not install the Microsoft Store update: {result.State}";
            }
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Store silent update install failed");
            FinishStoreProgress("with an error", completed: false);
            StatusMessage = $"Could not install the Microsoft Store update: {ex.Message}";
        }
    }

    private Task WatchStoreQueueAsync() =>
        _store.WatchQueueAsync(ReportStoreProgress, (outcome, completed, failed) => RunOnUi(() =>
        {
            _store.ReleaseQueueItem();
            FinishStoreProgress(outcome, completed);
            if (failed)
            {
                StatusMessage = $"Could not install the Microsoft Store update: {outcome}";
            }
        }));

    public void ReportStoreProgress(StoreUpdateProgress progress)
    {
        var now = Environment.TickCount64;
        int generation;
        lock (_progressGate)
        {
            if (progress.Phase == _reportedPhase && now - _reportedAt < 250)
            {
                return;
            }

            _reportedPhase = progress.Phase;
            _reportedAt = now;
            generation = _progressGeneration;
        }

        RunOnUi(() =>
        {
            if (generation == Volatile.Read(ref _progressGeneration))
            {
                SetStoreProgress(progress);
            }
        });
    }

    private void SetStoreProgress(StoreUpdateProgress progress)
    {
        if (progress.Phase != AppUpdateProgress.Phase && progress.Phase is not AppUpdatePhase.None)
        {
            _logger.Info($"Store update: {progress.Phase.ToString().ToLowerInvariant()}");
        }

        AppUpdateProgress = progress.Phase is AppUpdatePhase.Pending && !AppInfo.IsPackaged ? progress with { Text = "Waiting for the update…" } : progress;
    }

    private void FinishStoreProgress(string outcome, bool completed)
    {
        lock (_progressGate)
        {
            _progressGeneration++;
            _reportedPhase = AppUpdatePhase.None;
        }

        _logger.Info($"Store update: finished {outcome}");
        AppUpdateProgress = completed ? StoreUpdateProgress.From(AppUpdatePhase.Installing, 1, 0, 0) : StoreUpdateProgress.None;
    }

    private void RunOnUi(Action action)
    {
        if (_platform.HasThreadAccess)
        {
            action();
        }
        else
        {
            _platform.TryEnqueue(action);
        }
    }

    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        if (AppInfo.IsGitHubRelease)
        {
            await CheckOrInstallAppUpdateAsync().ConfigureAwait(true);
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            OpenUri(LatestReleaseUri);
            return;
        }

        if (!AppInfo.IsGitHubRelease)
        {
            ForceStoreScanAsync(scanAllApps: true).LogFailures(_logger, "Store scan");
        }

        OpenUri(AppInfo.IsPackaged ? _appUpdater.StoreUpdatesUri : _appUpdater.StoreListingUri);
    }

    private static readonly Uri LatestReleaseUri = new("https://github.com/hoobio/steward-companion/releases/latest");

    private static void OpenUri(Uri uri) => ShellOpen.Open(uri.OriginalString);

    private async Task SetStartupTaskAsync(bool? enable)
    {
        try
        {
            if (await _store.StartupTaskAsync(enable).ConfigureAwait(true) is not { } state)
            {
                if (_store.StartupTaskUnavailable)
                {
                    _isLoadingState = true;
                    StartWithWindows = false;
                    _isLoadingState = false;
                    CanStartWithWindows = false;
                    StartWithWindowsDescription = "Start with Windows is not available on this system";
                }

                return;
            }

            _isLoadingState = true;
            StartWithWindows = state is StartWithWindowsState.Enabled or StartWithWindowsState.EnabledByPolicy;
            _isLoadingState = false;
            CanStartWithWindows = AppInfo.IsGitHubRelease && state is StartWithWindowsState.Enabled or StartWithWindowsState.Disabled;
            StartWithWindowsDescription = state switch
            {
                _ when !AppInfo.IsGitHubRelease => "Only available in a released build",
                StartWithWindowsState.EnabledByPolicy => "Turned on by your organisation's policy",
                StartWithWindowsState.DisabledByPolicy => "Turned off by your organisation's policy",
                StartWithWindowsState.DisabledByUser => "Turned off in Windows Settings > Apps > Startup",
                _ => "Starts Steward in the tray when you sign in to Windows",
            };
        }
        catch (COMException ex)
        {
            StatusMessage = $"Could not read the Start with Windows setting: {ex.Message}";
        }
    }

    [RelayCommand(CanExecute = nameof(CanCheckOrInstallAppUpdate))]
    private async Task CheckOrInstallAppUpdateAsync()
    {
        if (AppInfo.IsGitHubRelease)
        {
            if (AppUpdate is not null)
            {
                await InstallAppUpdateAsync().ConfigureAwait(true);
            }
            else
            {
                await CheckAndConfirmAppUpdateAsync().ConfigureAwait(true);
            }

            return;
        }

        await CheckAndConfirmAppUpdateAsync().ConfigureAwait(true);
    }

    private async Task HandleStoreUpdateBannerActionAsync()
    {
        if (AppInfo.IsGitHubRelease)
        {
            await CheckOrInstallAppUpdateAsync().ConfigureAwait(true);
            return;
        }

        OpenUri(OperatingSystem.IsWindows() ? _appUpdater.StoreUpdatesUri : LatestReleaseUri);
    }

    public event EventHandler? AppUpdateFocusRequested;

    private bool _pendingAppUpdateFocus;

    public bool TakeAppUpdateFocusRequest()
    {
        var pending = _pendingAppUpdateFocus;
        _pendingAppUpdateFocus = false;
        return pending;
    }

    private async Task HandleStoreUpdateBannerActionFromBannerAsync()
    {
        if (!IsSignedIn)
        {
            await HandleStoreUpdateBannerActionAsync().ConfigureAwait(true);
            return;
        }

        _pendingAppUpdateFocus = true;
        NavigateToPageTag?.Invoke("settings");
        AppUpdateFocusRequested?.Invoke(this, EventArgs.Empty);
        if (CheckOrInstallAppUpdateCommand.CanExecute(null))
        {
            await CheckOrInstallAppUpdateCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private void DismissStatus() => StatusMessage = null;

    [RelayCommand]
    private Task StatusActionAsync() =>
        Failure == GateFailure.ClientOutdated ? HandleStoreUpdateBannerActionAsync()
        : HasApiRetry ? RetryApiAsync()
        : RefreshAsync();

    public void ReportClientOutdated(string message) => RunOnUi(() => EnterClientOutdated(message));

    private void EnterClientOutdated(string message)
    {
        if (Failure != GateFailure.ClientOutdated)
        {
            _logger.Warn(null, $"Steward API answered client_outdated: {message}");
        }

        _clientOutdatedAt = DateTimeOffset.Now;
        Failure = GateFailure.ClientOutdated;
        StatusMessage = message;
        PropagateAuthorized();
    }

    private async Task CheckAndConfirmAppUpdateAsync()
    {
        IsCheckingAppUpdate = true;
        try
        {
            await CheckAppUpdateAsync(forceStoreScan: true, scanAllApps: true).ConfigureAwait(true);
        }
        finally
        {
            IsCheckingAppUpdate = false;
        }
    }

    private bool CanInstallAppUpdate => AppUpdate is not null && !IsAppUpdateInProgress;

    private bool CanCheckOrInstallAppUpdate => !IsAppUpdateInProgress;

    [RelayCommand(CanExecute = nameof(CanInstallAppUpdate))]
    private async Task InstallAppUpdateAsync()
    {
        if (AppUpdate is null || (IsAppUpdateInProgress && _storeInstall is not { IsCompleted: false }))
        {
            return;
        }

        if (AppInfo.UpdateSource == AppUpdateSource.ReleasePage)
        {
            await InstallReleaseUpdateAsync(AppUpdate).ConfigureAwait(true);
            return;
        }

        if (!AppInfo.IsPackaged)
        {
            await InstallMsiUpdateAsync(AppUpdate).ConfigureAwait(true);
            return;
        }

        if (!_store.HasUpdates)
        {
            await CheckStoreUpdateAsync().ConfigureAwait(true);
        }

        if (_storeInstall is { IsCompleted: false } inFlight)
        {
            await inFlight.ConfigureAwait(true);
            return;
        }

        if (!_store.HasUpdates)
        {
            OpenUri(_appUpdater.StoreUpdatesUri);
            return;
        }

        _storeInstall = RequestStoreInstallAsync();
        await _storeInstall.ConfigureAwait(true);
    }

    private async Task RequestStoreInstallAsync()
    {
        try
        {
            WindowsStore.RegisterRestartForStoreUpdate(OwnerWindowHandle);
            _logger.Info("Store update install requested by the user");
            SetStoreProgress(StoreUpdateProgress.From(AppUpdatePhase.Pending, 0, 0, 0));
            var result = await _store.InstallAsync(silently: false, ReportStoreProgress).ConfigureAwait(true);
            FinishStoreProgress(result.State, result.Completed);
            if (result.Canceled)
            {
                return;
            }

            if (!result.Completed)
            {
                StatusMessage = $"Could not install the Microsoft Store update: {result.State}";
                OpenUri(_appUpdater.StoreUpdatesUri);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Store update install failed");
            FinishStoreProgress("with an error", completed: false);
            StatusMessage = $"Could not install the Microsoft Store update: {ex.Message}";
            OpenUri(_appUpdater.StoreUpdatesUri);
        }
    }

    private async Task CheckAsync(bool background, CancellationToken cancellationToken, bool noCache = false)
    {
        var succeeded = true;
        var state = _stateStore.Load();
        foreach (var addon in VisibleAddons())
        {
            try
            {
                await ProbeAddonAsync(addon, state, cancellationToken, noCache).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or OperationCanceledException)
            {
                _logger.Warn(ex, $"Addon manifest check failed for {addon.Id}");
                ReportFailure(ex, $"manifest:{addon.Id}", () => RetryProbeAddonAsync(addon.Id));
                succeeded = false;
            }
        }

        _lastCheckFailed = !succeeded;
        if (!await CheckProviderAddonsAsync(background, noCache).ConfigureAwait(true))
        {
            return;
        }

        ApplyStatus(background);

        if (succeeded)
        {
            _lastPass = DateTimeOffset.Now;
            UpdateLastCheckedText();
        }

        RecomputeSummary();

        await RefreshClientsAsync().ConfigureAwait(true);
        try
        {
            await AutoApplyAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or NotSupportedException or OperationCanceledException)
        {
            _logger.Warn(ex, "Auto-apply failed");
            ReportFailure(ex, "auto-apply", async () =>
            {
                await AutoApplyAsync().ConfigureAwait(true);
                return true;
            });
        }

        await NotifySavedVariablesChangedAsync().ConfigureAwait(true);
    }

    private async Task ProbeAddonAsync(ManagedAddon addon, AppState state, CancellationToken cancellationToken, bool noCache = false)
    {
        var releases = await _addonUpdater.ProbeChannelsAsync(addon, VisibleChannels, cancellationToken, noCache)
            .ConfigureAwait(true);
        _releases[addon.Id] = releases;
        _status[addon.Id] = AddonChannelStatus.Resolve(AddonGroups.StoredChannel(state.Channels, addon), releases, addon.Channels, addon.DefaultPreference);
        ResolveApiRetry($"manifest:{addon.Id}");
    }

    private async Task<bool> RetryProbeAddonAsync(string addonId)
    {
        if (VisibleAddons().FirstOrDefault(addon => addon.Id == addonId) is { } addon)
        {
            await ProbeAddonAsync(addon, _stateStore.Load(), CancellationToken.None).ConfigureAwait(true);
            ApplyStatus(background: true);
            RecomputeSummary();
        }

        return true;
    }

    private void SetGuilds(IReadOnlyList<AdminGuild> guilds, AdminGuild? current)
    {
        _isLoadingState = true;
        var wanted = guilds.Select(guild => (guild.Id, Role: GuildRoleLabel(guild))).ToList();
        if (!Guilds.Select(option => (option.Id, option.Role)).SequenceEqual(wanted))
        {
            Guilds.Clear();
            foreach (var guild in guilds)
            {
                Guilds.Add(new GuildOptionViewModel(IsScreenshot ? guild with { Name = ScreenshotPreview.GuildName, IconUrl = null } : guild, GuildRoleLabel(guild), _platform));
            }
        }

        SelectedGuild = Guilds.FirstOrDefault(option => option.Id == current?.Id);
        foreach (var option in Guilds)
        {
            option.IsCurrent = option == SelectedGuild;
        }

        _isLoadingState = false;
        OnPropertyChanged(nameof(GuildPickerVisibility));
        OnPropertyChanged(nameof(HasGuildChoice));
        OnPropertyChanged(nameof(GuildChevronVisibility));
    }

    private string GuildRoleLabel(AdminGuild guild) =>
        StewardClient.ResolveGuildFeatures(guild, _features).Contains(StewardClient.StewardFeature) ? "Officer" : "Member";

    public void ChooseGuildOption(GuildOptionViewModel option)
    {
        ArgumentNullException.ThrowIfNull(option);

        if (option != SelectedGuild)
        {
            SelectedGuild = option;
            return;
        }

        _stateStore.Update(state => state with { GuildId = option.Id });
        NotifySelectedGuildAsync(option.Id).LogFailures(_logger, "Telling Steward API the selected guild");
    }

    private async Task PromptForGuildAsync(string? storedGuildId)
    {
        if (_isChoosingGuild || ChooseGuild is null || !HasGuildChoice || Guilds.Any(option => option.Id == storedGuildId))
        {
            return;
        }

        _isChoosingGuild = true;
        try
        {
            var chosen = await ChooseGuild([.. Guilds], Guilds[0]).ConfigureAwait(true);
            if (chosen is null)
            {
                _guildPromptDeferred = true;
            }
            else if (Guilds.FirstOrDefault(option => option.Id == chosen.Id) is { } current)
            {
                _logger.Info($"Guild chosen at first run: {current.Id}");
                ChooseGuildOption(current);
            }
        }
        finally
        {
            _isChoosingGuild = false;
        }
    }

    private async Task RunGuildPromptAsync()
    {
        try
        {
            await PromptForGuildAsync(_stateStore.Load().GuildId).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Guild prompt failed");
        }
    }

    public void ResumeGuildPrompt()
    {
        if (_guildPromptDeferred)
        {
            _guildPromptDeferred = false;
            RunGuildPromptAsync().LogFailures(_logger, "Guild prompt");
        }
    }

    partial void OnSelectedGuildChanged(GuildOptionViewModel? value)
    {
        if (_isLoadingState || value is null)
        {
            return;
        }

        _guildId = value.Id;
        _stateStore.Update(state => state with { GuildId = value.Id });
        UpdateGuildFeatures();
        foreach (var option in Guilds)
        {
            option.IsCurrent = option == value;
        }

        SyncCharacterSyncRows();
        UpdateEventStream();
        RecomputeSummary();
        _ = SyncRosterLoggedAsync();
        NotifySelectedGuildAsync(value.Id).LogFailures(_logger, "Telling Steward API the selected guild");
    }

    private async Task SyncRosterLoggedAsync()
    {
        try
        {
            await SyncFileAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Guild roster pull after guild switch failed");
        }
    }

    private async Task NotifySelectedGuildAsync(string guildId)
    {
        try
        {
            await _stewardClient.SetSelectedGuildAsync(guildId, CancellationToken.None).ConfigureAwait(true);
            _logger.Info($"Told Steward API the selected guild is {guildId}");
        }
        catch (Exception ex) when (ex is StewardRequestException or HttpRequestException or SessionExpiredException or OperationCanceledException)
        {
            _logger.Warn(ex, $"Could not tell Steward API the selected guild is {guildId}");
        }
    }

    private void UpdateGuildFeatures()
    {
        var guild = _meGuilds.FirstOrDefault(g => g.Id == _guildId);
        _guildFeatures.Clear();
        _guildFeatures.UnionWith(StewardClient.ResolveGuildFeatures(guild, _features));
    }

    public IReadOnlyList<CharacterPushRoute> CharacterRoutes(SavedVariablesSnapshot snapshot) =>
        CharacterPushRouting.Route(snapshot, CharacterPushTargets(), _guildId);

    private string CharacterPushTargetsKey() => string.Join(
        '|',
        CharacterPushTargets().Select(target =>
            $"{target.GuildId}/{target.ProfessionsOnly}/{(target.SyncGuildNames is null ? "-" : string.Join(',', target.SyncGuildNames))}"));

    private IReadOnlyList<CharacterPushTarget> CharacterPushTargets() =>
    [
        .. _meGuilds
            .Select(guild => (guild.Id, guild.SyncGuildNames, Features: StewardClient.ResolveGuildFeatures(guild, _features)))
            .Where(guild => guild.Features.Contains(StewardClient.SyncFeature))
            .Select(guild => new CharacterPushTarget(guild.Id, !guild.Features.Contains(StewardClient.StewardFeature), guild.SyncGuildNames)),
    ];

    public Task<string?> RewriteGuildDataAsync() => SyncFileAsync(force: true);

    public async Task<string?> SyncFileAsync(bool force = false)
    {
        await _syncFileGate.WaitAsync().ConfigureAwait(true);
        try
        {
            return await PullAndWriteSyncFileAsync(force).ConfigureAwait(true);
        }
        finally
        {
            _syncFileGate.Release();
        }
    }

    private async Task<string?> PullAndWriteSyncFileAsync(bool force)
    {
        if (!IsSignedIn || !IsApiReachable || _userId is not { } userId)
        {
            _lastDirectorySync = default;
            return null;
        }

        var guildId = _guildId;
        SyncPayload payload;
        try
        {
            payload = await _guildSyncApi.PullAsync(guildId, [.. Installs.Select(install => install.Install)], _lastSync, CancellationToken.None).ConfigureAwait(true);
        }
        catch (SessionExpiredException)
        {
            _logger.Info($"Sync document for {guildId}: 401, session expired");
            SignOutTo(GateFailure.SessionExpired);
            return null;
        }
        catch (StewardRequestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden)
        {
            return null;
        }
        catch (ClientOutdatedException ex)
        {
            EnterClientOutdated(ex.Message);
            return null;
        }
        // The file on disk is kept and nothing is retried here: a wrong or partial document must never overwrite good data, and the next trigger asks again.
        catch (Exception ex) when (ex is StewardRequestException or HttpRequestException or TaskCanceledException or FormatException)
        {
            if (TransientHttp.IsTransient(ex))
            {
                _lastDirectorySync = default;
            }

            var message = $"Could not pull the sync document: {ex.Message}";
            if (message != _lastSyncFailure)
            {
                _logger.Warn(ex, $"Sync document for {guildId} failed, StewardSync.lua kept");
                _lastSyncFailure = message;
            }

            return message;
        }

        if (_userId != userId || _guildId != guildId)
        {
            return null;
        }

        _lastSyncFailure = null;
        _lastSync = payload;
        _lastSyncGuild = guildId;
        await WriteSyncFilesAsync([.. Installs.Select(install => install.Install)], payload, force).ConfigureAwait(true);
        await NotifySavedVariablesChangedAsync().ConfigureAwait(true);
        return null;
    }

    public async Task<string?> RestoreSyncFileAfterInstallAsync(WowInstall install)
    {
        if (_lastSync is not { } last || _lastSyncGuild != _guildId)
        {
            return await SyncFileAsync().ConfigureAwait(true);
        }

        var payload = await _guildSyncApi.LoadImagesAsync(last, [install], last, CancellationToken.None).ConfigureAwait(true);
        await _syncFileGate.WaitAsync().ConfigureAwait(true);
        try
        {
            if (!ReferenceEquals(_lastSync, last) || _lastSyncGuild != _guildId)
            {
                return null;
            }

            await WriteSyncFilesAsync([install], payload).ConfigureAwait(true);
            return null;
        }
        finally
        {
            _syncFileGate.Release();
        }
    }

    private Task WriteSyncFilesAsync(IReadOnlyList<WowInstall> installs, SyncPayload payload, bool force = false) => Task.Run(() =>
    {
        foreach (var install in installs)
        {
            GuildRosterSync.WriteIfChanged(install, payload, _stateStore, force, _logger);
        }
    });

    private async Task WriteSignedOutSyncFilesAsync(IReadOnlyList<WowInstall> installs, SyncPayload signedOut)
    {
        await _syncFileGate.WaitAsync().ConfigureAwait(true);
        try
        {
            if (_lastSync is null)
            {
                await WriteSyncFilesAsync(installs, signedOut).ConfigureAwait(true);
            }
        }
        finally
        {
            _syncFileGate.Release();
        }
    }

    private async Task SyncBannersAsync()
    {
        await SyncProductsAsync().ConfigureAwait(true);
        try
        {
            _allBanners = await _stewardClient.GetBannersAsync(CancellationToken.None).ConfigureAwait(true);
        }
        // Banners work signed in or out and must never fail visibly; a failed or malformed fetch keeps the last good set.
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.Warn(ex, "Banner fetch failed, keeping the last known banners");
            if (TransientHttp.IsTransient(ex))
            {
                _lastBannersSync = default;
            }

            return;
        }

        RefreshBanners();
    }

    public void ApplyBannersPreview(IReadOnlyList<Banner> banners)
    {
        _allBanners = banners;
        RefreshBanners();
    }

    private void RefreshBanners()
    {
        var dismissed = _stateStore.Load().DismissedBanners ?? new Dictionary<string, int>();
        var active = BannerFilter.Active(_allBanners, InstalledVersion, Channel, dismissed)
            .OrderByDescending(banner => BannerLevels.Parse(banner.Level))
            .ToList();
        List<object> shown = [.. _localBanners, .. active.Select(BannerContent)];
        if (shown.SequenceEqual(_shownBanners))
        {
            return;
        }

        _shownBanners = shown;
        Banners.Clear();
        foreach (var banner in _localBanners)
        {
            Banners.Add(banner);
        }

        foreach (var banner in active)
        {
            Banners.Add(BuildBanner(banner));
        }
    }

    private string BannerContent(Banner banner) => string.Join(
        '\n', (banner.Actions ?? []).Select(action => $"{action} {IsPageVisible(action.Page)}").Prepend($"{banner with { Channels = null, Actions = null }}"));

    // No server banner backs this, so it skips BannerFilter's id/revision dismissal bookkeeping and is never persisted.
    public void ShowLocalInfoBanner(
        string message, string? id = null, string? actionLabel = null, Action? action = null, Action? dismissed = null, string? detail = null, bool dismissible = true, BannerLevel level = BannerLevel.Info)
    {
        BannerViewModel? banner = null;
        var dismiss = new RelayCommand(() =>
        {
            _localBanners.Remove(banner!);
            dismissed?.Invoke();
            RefreshBanners();
        });
        var (background, foreground, glyph) = BannerLook(level);
        banner = new BannerViewModel
        {
            Id = id ?? Guid.NewGuid().ToString(),
            Revision = 0,
            Title = message,
            Message = detail ?? string.Empty,
            Background = background,
            IconForeground = foreground,
            IconGlyph = glyph,
            IsDismissible = dismissible,
            Actions = action is null ? [] : [new BannerActionViewModel { Label = actionLabel!, Command = new RelayCommand(action) }],
            DismissCommand = dismiss,
        };
        _localBanners.Add(banner);
        RefreshBanners();
    }

    private static (string Background, string Foreground, string Glyph) BannerLook(BannerLevel level) => level switch
    {
        BannerLevel.Success => ("SuccessTintBrush", "SystemFillColorSuccessBrush", Glyphs.CheckMark),
        BannerLevel.Warning => ("CautionTintBrush", "SystemFillColorCautionBrush", Glyphs.Warning),
        BannerLevel.Error => ("CriticalTintBrush", "SystemFillColorCriticalBrush", Glyphs.Error),
        _ => ("InfoTintBrush", "AccentTextFillColorPrimaryBrush", Glyphs.Info),
    };

    private void DismissBanner(Banner banner)
    {
        _stateStore.Update(state => state with
        {
            DismissedBanners = new Dictionary<string, int>(state.DismissedBanners ?? [], StringComparer.Ordinal)
            {
                [banner.Id] = banner.Revision,
            },
        });
        RefreshBanners();
    }

    private bool IsPageVisible(string? page) => page switch
    {
        "addons" => true,
        "settings" => true,
        "sync" => SyncVisibility,
        "guides" => GuidesVisibility,
        _ => false,
    };

    private BannerViewModel BuildBanner(Banner banner)
    {
        var dismissCommand = new RelayCommand(() => DismissBanner(banner));
        var actions = new List<BannerActionViewModel>();
        foreach (var action in banner.Actions ?? [])
        {
            switch (BannerActions.Parse(action.Type))
            {
                case BannerActionKind.StoreUpdate:
                    actions.Add(new BannerActionViewModel { Label = action.Label, Command = new AsyncRelayCommand(HandleStoreUpdateBannerActionFromBannerAsync) });
                    break;
                case BannerActionKind.OpenUrl when BannerActions.IsAllowedUrl(action.Url):
                    actions.Add(new BannerActionViewModel { Label = action.Label, Command = new RelayCommand(() => OpenUri(new Uri(action.Url!))) });
                    break;
                case BannerActionKind.Navigate when IsPageVisible(action.Page):
                    var page = action.Page!;
                    actions.Add(new BannerActionViewModel { Label = action.Label, Command = new RelayCommand(() => NavigateToPageTag?.Invoke(page)) });
                    break;
                // A dismiss action is always redundant: the close button already covers it when dismissible, and it is ignored otherwise.
            }
        }

        var (background, foreground, glyph) = BannerLook(BannerLevels.Parse(banner.Level));
        return new BannerViewModel
        {
            Id = banner.Id,
            Revision = banner.Revision,
            Title = banner.Title ?? string.Empty,
            Message = banner.Message ?? string.Empty,
            Background = background,
            IconForeground = foreground,
            IconGlyph = glyph,
            IsDismissible = banner.Dismissible,
            Actions = actions,
            DismissCommand = dismissCommand,
        };
    }

    private void UpdateEventStream()
    {
        var guildId = IsSignedIn && HasStewardFeature && !_eventsUnsupported ? _guildId : null;
        if (guildId == _eventsGuildId)
        {
            RecomputeLiveUpdatesState();
            return;
        }

        _eventsCts?.Cancel();
        _eventsCts?.Dispose();
        _eventsCts = null;
        _isEventStreamLive = false;
        _eventsGuildId = guildId;
        if (guildId is null)
        {
            RecomputeLiveUpdatesState();
            return;
        }

        _eventsCts = new CancellationTokenSource();
        RunEventStreamAsync(guildId, _eventsCts.Token).LogFailures(_logger, "Guild event stream");
        RecomputeLiveUpdatesState();
    }

    private async Task RunEventStreamAsync(string guildId, CancellationToken cancellationToken)
    {
        var attempt = 0;
        _logger.Info($"Guild event stream connecting for {guildId}");
        while (!cancellationToken.IsCancellationRequested)
        {
            var connectedAt = Stopwatch.GetTimestamp();
            var delay = TimeSpan.Zero;
            try
            {
                await foreach (var eventType in _stewardClient.StreamGuildEventsAsync(guildId, cancellationToken).ConfigureAwait(true))
                {
                    if (eventType == "ready")
                    {
                        _logger.Info($"Guild event stream ready for {guildId}");
                        _isEventStreamLive = true;
                        RecomputeLiveUpdatesState();
                        RetryApiNow();
                    }

                    if (eventType is "ready" or "roster-changed" or "members-changed" or "characters-changed")
                    {
                        QueueGuildPull();
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.Info($"Guild event stream stopped for {guildId}");
                return;
            }
            catch (SessionExpiredException)
            {
                _logger.Info($"Guild event stream dropped for {guildId}: 401, session expired");
                SignOutTo(GateFailure.SessionExpired);
                return;
            }
            catch (ClientOutdatedException)
            {
                _logger.Info($"Guild event stream giving up for {guildId}: client_outdated");
                _isEventStreamLive = false;
                _eventsUnsupported = true;
                RecomputeLiveUpdatesState();
                return;
            }
            catch (StewardRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            {
                _logger.Info($"Guild event stream giving up for {guildId}, status={ex.StatusCode}");
                _isEventStreamLive = false;
                _eventsUnsupported |= ex.StatusCode == HttpStatusCode.NotFound;
                RecomputeLiveUpdatesState();
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or StewardRequestException or TimeoutException or IOException or OperationCanceledException)
            {
                delay = StreamRetryDelay(ref attempt, connectedAt);
                _logger.Warn(ex, $"Guild event stream dropped for {guildId}, retrying in {delay}");
            }

            if (delay == TimeSpan.Zero)
            {
                delay = StreamRetryDelay(ref attempt, connectedAt);
                _logger.Info($"Guild event stream ended for {guildId}, retrying in {delay}");
            }

            _isEventStreamLive = false;
            RecomputeLiveUpdatesState();
            try
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void UpdateAccessEventStream()
    {
        var shouldRun = IsSignedIn && !_accessEventsUnsupported;
        if (shouldRun == _accessEventsRunning)
        {
            RecomputeLiveUpdatesState();
            return;
        }

        _accessEventsCts?.Cancel();
        _accessEventsCts?.Dispose();
        _accessEventsCts = null;
        _accessEventsRunning = shouldRun;
        _isAccessEventStreamLive = false;
        if (!shouldRun)
        {
            RecomputeLiveUpdatesState();
            return;
        }

        _accessEventsCts = new CancellationTokenSource();
        RunAccessEventStreamAsync(_accessEventsCts.Token).LogFailures(_logger, "Access event stream");
        RecomputeLiveUpdatesState();
    }

    private async Task RunAccessEventStreamAsync(CancellationToken cancellationToken)
    {
        var attempt = 0;
        _logger.Info("Access event stream connecting");
        while (!cancellationToken.IsCancellationRequested)
        {
            var connectedAt = Stopwatch.GetTimestamp();
            var delay = TimeSpan.Zero;
            try
            {
                await foreach (var eventType in _stewardClient.StreamAccessEventsAsync(cancellationToken).ConfigureAwait(true))
                {
                    if (!_isAccessEventStreamLive)
                    {
                        _logger.Info("Access event stream ready");
                        RetryApiNow();
                    }

                    _isAccessEventStreamLive = true;
                    RecomputeLiveUpdatesState();
                    if (eventType == "accessChanged")
                    {
                        QueueAccessRecheck();
                    }
                    else if (eventType == "bannersChanged")
                    {
                        _logger.Info("Access event stream: bannersChanged");
                        QueueBannerRefresh();
                    }
                    else if (eventType == "syncChanged")
                    {
                        _logger.Info("Access event stream: syncChanged");
                        QueueGuildPull();
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.Info("Access event stream stopped");
                return;
            }
            catch (SessionExpiredException)
            {
                _logger.Info("Access event stream dropped: 401, session expired");
                SignOutTo(GateFailure.SessionExpired);
                return;
            }
            catch (ClientOutdatedException)
            {
                _logger.Info("Access event stream giving up: client_outdated");
                _accessEventsUnsupported = true;
                _isAccessEventStreamLive = false;
                RecomputeLiveUpdatesState();
                return;
            }
            catch (StewardRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.Info($"Access event stream giving up, status={ex.StatusCode}");
                _accessEventsUnsupported = true;
                _isAccessEventStreamLive = false;
                RecomputeLiveUpdatesState();
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or StewardRequestException or TimeoutException or IOException or OperationCanceledException)
            {
                delay = StreamRetryDelay(ref attempt, connectedAt);
                _logger.Warn(ex, $"Access event stream dropped, retrying in {delay}");
            }

            if (delay == TimeSpan.Zero)
            {
                delay = StreamRetryDelay(ref attempt, connectedAt);
                _logger.Info($"Access event stream ended, retrying in {delay}");
            }

            _isAccessEventStreamLive = false;
            RecomputeLiveUpdatesState();
            try
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private static TimeSpan StreamRetryDelay(ref int attempt, long connectedAt)
    {
        if (Stopwatch.GetElapsedTime(connectedAt) >= HealthyStreamLifetime)
        {
            attempt = 0;
        }

        return TransientHttp.StreamBackoff(attempt++);
    }

    private void RecomputeLiveUpdatesState()
    {
        if (!IsSignedIn)
        {
            LiveUpdatesState = LiveUpdatesState.Hidden;
            return;
        }

        if (!IsApiReachable)
        {
            LiveUpdatesState = LiveUpdatesState.Reconnecting;
            return;
        }

        var guildOk = !HasStewardFeature || _eventsUnsupported || _isEventStreamLive;
        var accessOk = _accessEventsUnsupported || _isAccessEventStreamLive;
        LiveUpdatesState = guildOk && accessOk ? LiveUpdatesState.Live : LiveUpdatesState.Reconnecting;
    }

    private void QueueAccessRecheck()
    {
        _accessRecheckPending = true;
        if (!_isAccessRechecking)
        {
            RunAccessRecheckAsync().LogFailures(_logger, "Access recheck");
        }
    }

    private async Task RunAccessRecheckAsync()
    {
        _isAccessRechecking = true;
        try
        {
            while (_accessRecheckPending)
            {
                await Task.Delay(AccessEventDebounce).ConfigureAwait(true);
                // A background pass in flight may have read /api/me before the change, or skipped it while the stream was live.
                if (_isChecking)
                {
                    continue;
                }

                _accessRecheckPending = false;
                await RecheckAuthorizationAsync(CancellationToken.None).ConfigureAwait(true);
            }
        }
        finally
        {
            _isAccessRechecking = false;
        }
    }

    private void QueueBannerRefresh()
    {
        _bannerRefreshPending = true;
        if (!_isBannerRefreshing)
        {
            RunBannerRefreshAsync().LogFailures(_logger, "Banner refresh");
        }
    }

    private async Task RunBannerRefreshAsync()
    {
        _isBannerRefreshing = true;
        try
        {
            while (_bannerRefreshPending)
            {
                await Task.Delay(AccessEventDebounce).ConfigureAwait(true);
                _bannerRefreshPending = false;
                _lastBannersSync = DateTimeOffset.Now;
                await SyncBannersAsync().ConfigureAwait(true);
                _logger.Info("Banners refetched from bannersChanged event");
            }
        }
        finally
        {
            _isBannerRefreshing = false;
        }
    }

    private void QueueGuildPull()
    {
        _guildPullPending = true;
        if (!_isGuildPulling)
        {
            RunGuildPullAsync().LogFailures(_logger, "Guild pull");
        }
    }

    private async Task RunGuildPullAsync()
    {
        _isGuildPulling = true;
        try
        {
            while (_guildPullPending)
            {
                await Task.Delay(GuildEventDebounce).ConfigureAwait(true);
                _guildPullPending = false;
                try
                {
                    await SyncFileAsync().ConfigureAwait(true);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Guild pull from event failed");
                }
            }
        }
        finally
        {
            _isGuildPulling = false;
        }
    }

    public async Task SavedVariablesWrittenAsync()
    {
        await PushCharacterSyncAsync().ConfigureAwait(true);
        await NotifySavedVariablesChangedAsync().ConfigureAwait(true);
    }

    private void SyncJourneyWatchers()
    {
        _journeyWatchers ??= new SavedVariablesWatcherSet(JourneyFile.FileName, _ => QueueJourneyUpload(), _platform, _logger);
        _journeyWatchers.Sync(Installs.Select(install => install.FlavourPath));
    }

    private void QueueJourneyUpload() => UploadJourneysAsync().LogFailures(_logger, "Journey upload");

    private async Task UploadJourneysAsync()
    {
        _pendingJourneyUpload = true;
        if (_isUploadingJourneys)
        {
            return;
        }

        _isUploadingJourneys = true;
        try
        {
            while (_pendingJourneyUpload && IsAuthorized && CanPushCharacters && DateTimeOffset.Now >= ForeverSchedule.Launch.Start)
            {
                _pendingJourneyUpload = false;
                var flavourPaths = PresentInstalls
                    .Where(install => ForeverLaunch.ReadsCharacters(install.Install.ProductCode, DateTimeOffset.Now))
                    .Select(install => install.FlavourPath)
                    .ToList();
                var result = await Task.Run(() => _journeyUploader.UploadAsync(flavourPaths, CancellationToken.None)).ConfigureAwait(true);
                var before = (JourneyError, JourneyCount);
                UpdateJourneyStatus();
                if ((JourneyError, JourneyCount) != before)
                {
                    _logger.Info($"Journey upload: {JourneyError ?? JourneyCount ?? "nothing uploaded"}");
                }
                if (result == JourneyPassResult.SessionExpired)
                {
                    _logger.Info("Journey upload: 401, session expired");
                    SignOutTo(GateFailure.SessionExpired);
                    return;
                }
            }
        }
        finally
        {
            _pendingJourneyUpload = false;
            _isUploadingJourneys = false;
        }
    }

    private void UpdateJourneyStatus()
    {
        if (!CanPushCharacters)
        {
            JourneyError = null;
            JourneyCount = null;
            return;
        }

        var records = _stateStore.Load().JourneyUploads.Values.ToList();
        var failed = records.Where(record => record.Error is not null).MaxBy(record => record.ErrorAt);
        var uploaded = records.Where(record => record.UploadedAt is not null).ToList();
        JourneyError = failed is not null && (failed.ErrorAt ?? default) >= (uploaded.Max(record => record.UploadedAt) ?? default)
            ? failed.Error
            : null;
        JourneyCount = uploaded.Count == 0
            ? null
            : $"{uploaded.Count} character{(uploaded.Count == 1 ? "" : "s")} uploaded, last {SyncViewModel.Relative(uploaded.Max(record => record.UploadedAt))}";
    }

    public bool IsCharacterPushCurrent(string guildId, string flavourPath, string? charactersFingerprint)
    {
        if (charactersFingerprint is null)
        {
            return false;
        }

        var state = _stateStore.Load();
        var key = AppStateStore.CharacterSyncKey(guildId, flavourPath);
        return !CharacterPushGate.ShouldPush(charactersFingerprint, state.CharacterSync, key)
            && state.CharacterSync.GetValueOrDefault(key)?.Error is null;
    }

    public bool IsGuildDataWritten(string flavourPath, string addOnsPath) =>
        _stateStore.Load().GuildRosterSync.TryGetValue(flavourPath, out var written)
        && written == StewardSyncFile.ReadFingerprint(addOnsPath);

    public IReadOnlyDictionary<string, CharacterPushOutcome> GetCharacterOutcomes(string guildId, string flavourPath) =>
        _stateStore.Load().CharacterSync.GetValueOrDefault(AppStateStore.CharacterSyncKey(guildId, flavourPath))?.Characters
        ?? new Dictionary<string, CharacterPushOutcome>();

    public string DescribeRejection(string guildId, string characterGuid, string reason) =>
        reason == CharacterSyncRejectionCopy.NotLinkedReason && guildId == _guildId
            ? CharacterSyncRejectionCopy.DescribeNotLinked(
                characterGuid,
                HasRosterFeature ? LastDirectory?.Characters : null,
                LastDirectory?.People,
                _userId)
            : CharacterSyncRejectionCopy.Describe(reason);

    public async Task PushCharacterSyncAsync(bool force = false)
    {
        _pendingPush = force || _pendingPush == true;
        if (_isPushing)
        {
            return;
        }

        _isPushing = true;
        try
        {
            while (_pendingPush is { } next)
            {
                _pendingPush = null;
                await PushCharacterSyncOnceAsync(next).ConfigureAwait(true);
            }
        }
        finally
        {
            _isPushing = false;
        }
    }

    private async Task PushCharacterSyncOnceAsync(bool force)
    {
        if (CharacterPushTargets().Count == 0)
        {
            return;
        }

        if (force && !await EnsureAuthorizedForActionAsync(CancellationToken.None).ConfigureAwait(true))
        {
            return;
        }

        if (CharacterPushTargets().Count == 0)
        {
            return;
        }

        foreach (var install in PresentInstalls.ToList())
        {
            if (await PushCharacterSyncAsync(install, force).ConfigureAwait(true))
            {
                return;
            }
        }
    }

    private async Task<bool> PushCharacterSyncAsync(WowInstallViewModel install, bool force)
    {
        SavedVariablesSnapshot? snapshot;
        try
        {
            var product = install.Install.ProductCode;
            snapshot = await Task.Run(() => ReadStewardSavedVariables(install.FlavourPath, product)).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            SetCharacterSyncRow(install, $"Could not read the Steward saved variables: {ex.Message}", CharacterPushTargets().Select(target => target.GuildId));
            return false;
        }

        var routes = snapshot is null ? [] : CharacterRoutes(snapshot);
        if (routes.Count == 0)
        {
            if (force)
            {
                SetCharacterSyncRow(
                    install,
                    snapshot is { HasAccountData: true, Characters.Count: > 0 }
                        ? "No characters on a server's guild list."
                        : "No Steward saved variables with characters found for this install.",
                    []);
            }

            return false;
        }

        var attempted = false;
        var posted = false;
        string? error = null;
        foreach (var route in routes)
        {
            var result = await PushCharacterRouteAsync(install, snapshot!, route, force).ConfigureAwait(true);
            if (result.SignedOut)
            {
                return true;
            }

            attempted |= result.Attempted;
            posted |= result.Posted;
            error ??= result.Error is null || routes.Count == 1 ? result.Error : $"{GuildName(route.GuildId)}: {result.Error}";
        }

        if (attempted)
        {
            SetCharacterSyncRow(install, error, routes.Select(route => route.GuildId));
        }

        if (posted)
        {
            _lastDirectorySync = DateTimeOffset.Now;
            await SyncFileAsync().ConfigureAwait(true);
        }

        return false;
    }

    private string GuildName(string guildId) => IsScreenshot ? ScreenshotPreview.GuildName : _meGuilds.FirstOrDefault(g => g.Id == guildId)?.Name ?? guildId;

    private async Task<(bool Attempted, bool Posted, bool SignedOut, string? Error)> PushCharacterRouteAsync(
        WowInstallViewModel install,
        SavedVariablesSnapshot snapshot,
        CharacterPushRoute route,
        bool force)
    {
        var guildId = route.GuildId;
        var key = AppStateStore.CharacterSyncKey(guildId, install.FlavourPath);
        var characters = route.Scope.Characters;
        var fingerprint = route.Scope.Fingerprint!;
        var state = _stateStore.Load();
        var last = state.CharacterSync.GetValueOrDefault(key);
        var plan = route.ProfessionsOnly
            ? ProfessionsPushSelection.Select(
                characters,
                snapshot.Professions,
                snapshot.Catalogue,
                last,
                guildId == _guildId ? LastDirectory?.Characters : null,
                _userId,
                force,
                snapshot.Gear,
                snapshot.Forwarded)
            : null;
        var gateOpen = plan is null
            ? CharacterPushGate.ShouldPush(fingerprint, state.CharacterSync, key)
            : plan.HasWork && !(last is { Error: not null } && last.Fingerprint == fingerprint);
        if ((!force && !gateOpen) || !CharacterPushTargets().Any(target => target.GuildId == guildId))
        {
            return (false, false, false, null);
        }

        if (force)
        {
            state.CharacterSyncBatches.Remove(key);
        }

        var sentCharacters = plan?.Characters ?? characters;
        var sentCatalogue = plan is { SendCatalogue: false } || snapshot.Catalogue.Count == 0 ? null : snapshot.Catalogue;
        var batchFingerprint = plan is null ? fingerprint : CharacterSyncMapping.Fingerprint(sentCharacters, snapshot.Professions, sentCatalogue, gear: snapshot.Gear, forwarded: snapshot.Forwarded);
        var batchId = ResolveBatchId(state, key, batchFingerprint);
        var request = new CharacterSyncRequest(
            batchId,
            InstalledVersion,
            [.. sentCharacters.Select(c => CharacterSyncMapping.ToEntry(c, snapshot.Professions, snapshot.Gear, snapshot.Forwarded))],
            sentCatalogue,
            route.Scope.GuildRanks is null ? null : CharacterSyncMapping.ToSync(route.Scope.GuildRanks),
            route.Scope.GuildInvites);

        try
        {
            var result = await _stewardClient.PostCharacterSyncAsync(guildId, request, CancellationToken.None).ConfigureAwait(true);
            // Steward API answers a replayed batchId with accepted 0 and no rejections, which says nothing about each character.
            if (plan is not null && result.Replay)
            {
                _stateStore.Update(current =>
                {
                    current.CharacterSyncBatches.Remove(key);
                    return current;
                });
                return (false, false, false, null);
            }

            var rejections = result.Rejected.ToDictionary(r => r.CharacterGuid, r => r.Reason, StringComparer.Ordinal);
            var outcomes = plan is not null
                ? ProfessionsPushSelection.Merge(last?.Characters, plan, rejections)
                : characters.ToDictionary(
                    c => c.CharacterGuid,
                    c => rejections.TryGetValue(c.CharacterGuid, out var reason)
                        ? new CharacterPushOutcome(false, reason)
                        : new CharacterPushOutcome(true),
                    StringComparer.Ordinal);
            var catalogueFingerprint = plan is null ? null : plan.SendCatalogue ? plan.CatalogueFingerprint : last?.CatalogueFingerprint;
            RecordCharacterPush(key, new CharacterPushRecord(fingerprint, DateTimeOffset.Now, result.Accepted, Characters: outcomes, CatalogueFingerprint: catalogueFingerprint));
            _logger.Info(
                $"Character push for {guildId} {install.FlavourPath}: {result.Accepted} accepted, {result.Rejected.Count} rejected");
            return (true, true, false, null);
        }
        catch (SessionExpiredException)
        {
            _logger.Info($"Character push for {guildId} {install.FlavourPath}: 401, session expired");
            SignOutTo(GateFailure.SessionExpired);
            return (true, false, true, null);
        }
        catch (StewardRequestException ex)
        {
            _logger.Warn(ex, $"Character push for {guildId} {install.FlavourPath} rejected, status={ex.StatusCode}");
            var message = ex.StatusCode == HttpStatusCode.Forbidden
                ? "Your account can't sync this guild."
                : ex.Body ?? ex.Message;
            RecordCharacterPush(key, plan is null
                ? new CharacterPushRecord(fingerprint, DateTimeOffset.Now, 0, message)
                : new CharacterPushRecord(fingerprint, DateTimeOffset.Now, 0, message, last?.Characters, last?.CatalogueFingerprint));
            return (true, false, false, message);
        }
        catch (StewardThrottledException)
        {
            _logger.Info($"Character push for {guildId} {install.FlavourPath}: 429, throttled");
            return (true, false, false, "Sent too recently, trying again shortly");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.Warn(ex, $"Character push for {guildId} {install.FlavourPath} failed, Steward API unreachable");
            if (TransientHttp.IsTransient(ex))
            {
                _lastGuildSync = default;
            }

            return (true, false, false, "Steward unreachable, retrying");
        }
    }

    private void RecordCharacterPush(string key, CharacterPushRecord record) => _stateStore.Update(state =>
    {
        state.CharacterSync[key] = record;
        return state;
    });

    private string ResolveBatchId(AppState state, string key, string fingerprint)
    {
        var pending = state.CharacterSyncBatches.GetValueOrDefault(key);
        var batchId = CharacterPushGate.ResolveBatchId(pending, fingerprint, Guid.NewGuid().ToString());
        _stateStore.Update(current =>
        {
            current.CharacterSyncBatches[key] = new CharacterSyncBatch(fingerprint, batchId);
            return current;
        });
        return batchId;
    }

    internal static SavedVariablesSnapshot? ReadStewardSavedVariables(string flavourPath, string? productCode) =>
        ForeverLaunch.ReadsCharacters(productCode, DateTimeOffset.Now) ? StewardSavedVariables.Read(flavourPath) : null;

    private static IReadOnlyList<string> RoutedGuildIds(WowInstall install, IReadOnlyList<CharacterPushTarget> targets, string? guildId)
    {
        try
        {
            return ReadStewardSavedVariables(install.FlavourPath, install.ProductCode) is { } snapshot
                ? [.. CharacterPushRouting.Route(snapshot, targets, guildId).Select(route => route.GuildId)]
                : [];
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static DateTimeOffset? LastCharacterPushAt(AppState state, string flavourPath, IEnumerable<string> guildIds) =>
        guildIds
            .Select(guildId => state.CharacterSync.GetValueOrDefault(AppStateStore.CharacterSyncKey(guildId, flavourPath))?.PushedAt)
            .Max();

    private void SetCharacterSyncRow(WowInstallViewModel install, string? error, IEnumerable<string> routedGuildIds)
    {
        var pushedAt = LastCharacterPushAt(_stateStore.Load(), install.FlavourPath, routedGuildIds);
        var existing = CharacterSyncRows.FirstOrDefault(row => row.FlavourPath == install.FlavourPath);
        var row = new CharacterSyncRowViewModel(install.DisplayName, install.FlavourPath, pushedAt, error);
        if (existing is null)
        {
            CharacterSyncRows.Add(row);
        }
        else
        {
            CharacterSyncRows[CharacterSyncRows.IndexOf(existing)] = row;
        }
    }

    private Task RefreshClientsAsync() =>
        _clientsRefresh is { IsCompleted: false } running ? running : _clientsRefresh = SnapshotClientsAsync();

    private async Task SnapshotClientsAsync()
    {
        var clients = await Task.Run(WowClient.Snapshot).ConfigureAwait(true);
        foreach (var install in Installs)
        {
            install.RefreshClientRunning(clients);
        }

        RestedXp.SetInstalls(PresentInstalls);
    }

    private async Task AutoApplyAsync()
    {
        if (_isAutoApplying || IsSigningIn || !IsSignedIn)
        {
            return;
        }

        var state = _stateStore.Load();
        var mode = AppStateStore.ParseAutoUpdate(state.AutoUpdate);
        if (mode == AutoUpdateMode.Never)
        {
            return;
        }

        _isAutoApplying = true;
        try
        {
            await RunBoundedAsync(Installs.ToList().SelectMany(install => install.TopRows.ToList().Select(row => (Func<Task>)(() =>
                (mode != AutoUpdateMode.OutOfGame || !install.IsClientRunning)
                && row.CanAutoApply
                && !AppStateStore.IsExcludedFromUpdates(state, install.FlavourPath, row.AddonId)
                    ? row.UpdateCommand.ExecuteAsync(null)
                    : Task.CompletedTask)))).ConfigureAwait(true);
        }
        finally
        {
            _isAutoApplying = false;
            RecomputeSummary();
        }
    }

    private void ApplyStatus(bool background)
    {
        foreach (var install in Installs)
        {
            install.ApplyStatus(_status, background);
        }

        ApplyChannelStatus();
    }

    private void ApplyChannelStatus()
    {
        foreach (var channel in AddonChannels)
        {
            if (_status.TryGetValue(channel.AddonId, out var status))
            {
                channel.Apply(status);
            }
        }
    }

    private void ReconcileFeatureGating()
    {
        var visibleIds = AllVisibleAddons().Select(addon => addon.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var id in _status.Keys.Where(id => !visibleIds.Contains(id)).ToList())
        {
            _status.Remove(id);
        }

        foreach (var id in _releases.Keys.Where(id => !visibleIds.Contains(id)).ToList())
        {
            _releases.Remove(id);
        }

        foreach (var install in Installs)
        {
            install.SyncAddons(AddonsFor(install.Install));
        }

        RebuildAddonChannels();
        SyncRestedXpRows();
        SyncCharacterSyncRows();
        OnPropertyChanged(nameof(IsCurseForgeEnabled));
        OnPropertyChanged(nameof(CurseForgeSettingVisibility));
        OnPropertyChanged(nameof(RestedXpSettingVisibility));
        OnPropertyChanged(nameof(GetAddonsVisibility));
    }

    private void SyncCharacterSyncRows() => SyncCharacterSyncRowsAsync().LogFailures(_logger, "Listing character sync status");

    private async Task SyncCharacterSyncRowsAsync()
    {
        var generation = ++_characterRowsGeneration;
        if (!CanPushCharacters)
        {
            CharacterSyncRows.Clear();
            return;
        }

        var known = new HashSet<string>(Installs.Select(install => install.FlavourPath), StringComparer.OrdinalIgnoreCase);
        foreach (var gone in CharacterSyncRows.Where(row => !known.Contains(row.FlavourPath)).ToList())
        {
            CharacterSyncRows.Remove(gone);
        }

        var wanted = Installs.Where(NeedsCharacterRow).ToList();
        var targets = CharacterPushTargets();
        var guildId = _guildId;
        var routes = wanted.Count == 0
            ? []
            : await Task.Run(() => wanted.ConvertAll(install => (Install: install, Routed: RoutedGuildIds(install.Install, targets, guildId)))).ConfigureAwait(true);
        if (generation != _characterRowsGeneration)
        {
            return;
        }

        var state = _stateStore.Load();
        foreach (var (install, routed) in routes.Where(route => NeedsCharacterRow(route.Install)))
        {
            var existing = CharacterSyncRows.FirstOrDefault(r => r.FlavourPath == install.FlavourPath);
            var error = routed
                .Select(guildId => state.CharacterSync.GetValueOrDefault(AppStateStore.CharacterSyncKey(guildId, install.FlavourPath))?.Error)
                .FirstOrDefault(message => message is not null);
            var row = new CharacterSyncRowViewModel(install.DisplayName, install.FlavourPath, LastCharacterPushAt(state, install.FlavourPath, routed), error);
            if (existing is null)
            {
                CharacterSyncRows.Add(row);
            }
            else
            {
                CharacterSyncRows[CharacterSyncRows.IndexOf(existing)] = row;
            }
        }

        _characterRowsGuildId = guildId;
    }

    private bool NeedsCharacterRow(WowInstallViewModel install) =>
        _characterRowsGuildId != _guildId || !CharacterSyncRows.Any(row => row.FlavourPath == install.FlavourPath);

    private void RebuildAddonChannels()
    {
        var visible = AllVisibleAddons();
        var visibleIds = visible.Select(addon => addon.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var gone in AddonChannels.Where(channel => !visibleIds.Contains(channel.AddonId)).ToList())
        {
            AddonChannels.Remove(gone);
        }

        foreach (var addon in visible)
        {
            if (!AddonChannels.Any(channel => string.Equals(channel.AddonId, addon.Id, StringComparison.OrdinalIgnoreCase)))
            {
                AddonChannels.Add(new AddonChannelViewModel(addon, _stateStore, OnChannelChanged, _platform));
            }
        }

        ApplyChannelStatus();
    }

    partial void OnMinimizeToTrayChanged(bool value)
    {
        if (_isLoadingState)
        {
            return;
        }

        _stateStore.Update(state => state with { MinimizeToTray = value });
    }

    partial void OnCloseToTrayChanged(bool value)
    {
        if (_isLoadingState)
        {
            return;
        }

        _stateStore.Update(state => state with { CloseToTray = value });
    }

    partial void OnRestedXpEnabledChanged(bool value)
    {
        if (_isLoadingState)
        {
            return;
        }

        _stateStore.Update(state => state with { RestedXpEnabled = value });
        SyncGuideInstalls();
        if (value)
        {
            ResumeGuidesAsync().LogFailures(_logger, "Resuming RestedXP guide sync");
        }
        else
        {
            RestedXp.DismissPendingSignIn();
        }
    }

    private async Task ResumeGuidesAsync()
    {
        await RestedXp.RefreshSessionAsync().ConfigureAwait(true);
        await CheckGuidesAsync().ConfigureAwait(true);
    }

    partial void OnCurseForgeEnabledChanged(bool value)
    {
        if (_isLoadingState)
        {
            return;
        }

        _stateStore.Update(state => state with { CurseForgeEnabled = value });
        ReconcileFeatureGating();
        foreach (var install in Installs)
        {
            _ = install.RescanLocalAsync();
        }

        OnPropertyChanged(nameof(UpdateAllVisibility));
        OnPropertyChanged(nameof(AdoptAllVisibility));
        OnPropertyChanged(nameof(AdoptAllAccessibleName));
        EvaluateCurseForgeDefaultHandlerAsync().LogFailures(_logger, "CurseForge link handler check");
        if (value && IsCurseForgeEnabled)
        {
            ProbeAddedProviderAddonsAsync([.. VisibleAddons().Where(addon => addon.IsCurseForge), .. AllProviderAddons()])
                .LogFailures(_logger, "Checking CurseForge addons");
        }
    }

    partial void OnAutoUpdateIndexChanged(int value)
    {
        if (_isLoadingState)
        {
            return;
        }

        var auto = value switch
        {
            0 => "always",
            2 => "never",
            _ => "out-of-game",
        };
        _stateStore.Update(state => state with { AutoUpdate = auto });
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_isLoadingState)
        {
            return;
        }

        if (AppInfo.IsPackaged)
        {
            SetStartupTaskAsync(value).LogFailures(_logger, "Changing the start with Windows setting");
            return;
        }

        if (!AppInfo.IsGitHubRelease)
        {
            return;
        }

        try
        {
            StartupRegistration.Set(value);
        }
        catch (Exception ex) when (!OperatingSystem.IsWindows() && ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _logger.Warn(ex, "Could not change the start on login setting");
            StatusMessage = $"Could not change the start on login setting: {ex.Message}";
        }
    }

    partial void OnAvatarUriChanged(Uri? value) => _avatarImage = value is null ? null : _platform.ImageFromUri(value, 40);

    private void OnChannelChanged(string addonId, string channel)
    {
        if (!_releases.TryGetValue(addonId, out var releases))
        {
            return;
        }

        if (AllVisibleAddons().FirstOrDefault(a => string.Equals(a.Id, addonId, StringComparison.OrdinalIgnoreCase)) is not { } addon)
        {
            return;
        }

        _status[addonId] = AddonChannelStatus.Resolve(channel, releases, addon.Channels, addon.DefaultPreference);
        foreach (var child in AllVisibleAddons().Where(child => string.Equals(child.Parent, addonId, StringComparison.OrdinalIgnoreCase)))
        {
            if (_releases.TryGetValue(child.Id, out var childReleases))
            {
                _status[child.Id] = AddonChannelStatus.Resolve(channel, childReleases, child.Channels, child.DefaultPreference);
            }
        }

        ApplyStatus(background: false);
        RecomputeSummary();
    }

    private WowInstallViewModel AddInstall(WowInstall install, bool isAddedByUser)
    {
        var viewModel = new WowInstallViewModel(
            install,
            install.ProductCode is { } product && _supportedProducts.TryGetValue(product, out var productName) ? productName : null,
            _stateStore.Load().InstallLabels.GetValueOrDefault(install.FlavourPath),
            AddonsFor(install),
            ExcludedFoldersForOthers,
            IdentifyProviderAddonsAsync,
            ReconcileProviderAddons,
            UnmanageProviderAddon,
            ConfirmAdoptAsync,
            _addonUpdater,
            _stateStore,
            (addon, ct) => EnsureAuthorizedForAddonAsync(install.FlavourPath, addon, ct),
            () => IsCurseForgeEnabled,
            ShowChannelDialogFor,
            ConfirmUninstallAsync,
            install => ConfirmRemoveInstallAsync(install.FlavourPath).LogFailures(_logger, $"Removing install {install.FlavourPath}"),
            OnClientExited,
            (addonId, wowInstall) => string.Equals(addonId, StewardGuidesAddon.AddonId, StringComparison.OrdinalIgnoreCase)
                ? RestedXp.RewriteAfterInstallAsync(wowInstall)
                : AfterStewardInstalled?.Invoke(wowInstall) ?? Task.CompletedTask,
            InstallRequirementsAsync,
            _platform,
            _logger)
        {
            IsAddedByUser = isAddedByUser,
        };
        viewModel.OpenAddonSettings = row => AddonSettings.OpenAsync(row).LogFailures(_logger, $"Opening settings for {row.AddonId}");
        viewModel.ConfirmCascadeUninstall = ConfirmCascadeUninstallAsync;
        viewModel.AddonsUninstalled = ShowUninstallUndo;
        viewModel.SetIsAdmin(IsAdminFor);
        viewModel.RowsChanged += OnInstallRowsChanged;
        Installs.Insert(
            install.ProductCode == ForeverLaunch.LiveProduct
                ? Installs.TakeWhile(other => other.Install.ProductCode == ForeverLaunch.LiveProduct).Count()
                : Installs.Count,
            viewModel);
        RebuildAddonChannels();
        SyncGuideInstalls();
        SyncCharacterSyncRows();
        return viewModel;
    }

    private void OnInstallRowsChanged(object? sender, EventArgs e)
    {
        if (!_rowsChangeQueued)
        {
            _rowsChangeQueued = _platform.TryEnqueue(ApplyRowsChange);
        }
    }

    private void ApplyRowsChange()
    {
        _rowsChangeQueued = false;
        if (IsDisposed)
        {
            return;
        }

        var hidden = _stateStore.Load().HiddenAddons.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var install in Installs)
        {
            install.SyncHidden(hidden);
        }

        SyncRestedXpRows();
        RecomputeSummary();
    }

    private void OnClientExited(WowInstallViewModel install)
    {
        RestedXp.Confirm(install.FlavourPath);
        ClearForeverCopyClientRunning();
        NotifySavedVariablesChangedAsync().LogFailures(_logger, "Reloading saved variables");
        AutoApplyAsync().LogFailures(_logger, "Auto-apply after the game closed");
        QueueJourneyUpload();
    }

    private Task NotifySavedVariablesChangedAsync() => SavedVariablesChanged?.Invoke() ?? Task.CompletedTask;

    private void RecomputeSummary()
    {
        foreach (var name in SummaryNames)
        {
            OnPropertyChanged(name);
        }

        RecomputeTable();
    }

    private void StartRecheckTimer()
    {
        if (_recheckTimer is null)
        {
            _recheckTimer = _platform.CreateTimer();
            _recheckTimer.Interval = TickInterval;
            _recheckTimer.IsRepeating = true;
            _recheckTimer.Tick += (_, _) => OnTick();
        }

        _recheckTimer.Start();
    }

    private void OnTick()
    {
        UpdateLastCheckedText();
        RestedXp.RefreshRelativeTimes();
        SyncJourneyWatchers();
        UpdateJourneyStatus();
        QueueJourneyUpload();
        NotifySavedVariablesChangedAsync().LogFailures(_logger, "Reloading saved variables");
        if (!_isChecking)
        {
            RunBackgroundPassAsync().LogFailures(_logger, "Background pass");
            return;
        }

        AutoApplyForCurrentClientsAsync().LogFailures(_logger, "Auto-apply");
    }

    private async Task AutoApplyForCurrentClientsAsync()
    {
        await RefreshClientsAsync().ConfigureAwait(true);
        await AutoApplyAsync().ConfigureAwait(true);
    }

    private async Task<bool> RunBackgroundPassAsync()
    {
        if (_isChecking)
        {
            return false;
        }

        _isChecking = true;
        try
        {
            var result =Failure == GateFailure.ClientOutdated && DateTimeOffset.Now - _clientOutdatedAt < GuildSyncFallbackInterval
                ? AuthCheckResult.ClientOutdated
                : _isAccessEventStreamLive && IsAuthorized && IsApiReachable && !IsDue(_lastAuthCheck, GuildSyncFallbackInterval)
                    ? AuthCheckResult.Authorized
                    : await RecheckAuthorizationAsync(CancellationToken.None).ConfigureAwait(true);
            if (result == AuthCheckResult.Authorized)
            {
                var guildSyncDue = !_isEventStreamLive || IsDue(_lastGuildSync, GuildSyncFallbackInterval);
                await CheckAsync(background: true, CancellationToken.None).ConfigureAwait(true);
                if (guildSyncDue)
                {
                    _lastGuildSync = DateTimeOffset.Now;
                    await PushCharacterSyncAsync().ConfigureAwait(true);
                }
                if (IsDue(_lastDirectorySync, GuildSyncFallbackInterval))
                {
                    _lastDirectorySync = DateTimeOffset.Now;
                    await SyncFileAsync().ConfigureAwait(true);
                }
                if (IsDue(_lastBannersSync, GuildSyncFallbackInterval))
                {
                    _lastBannersSync = DateTimeOffset.Now;
                    await SyncBannersAsync().ConfigureAwait(true);
                }
            }
            else if (result == AuthCheckResult.Unreachable && _addonCatalogue is not null)
            {
                await CheckAsync(background: true, CancellationToken.None).ConfigureAwait(true);
            }

            // The update check uses no route behind /api/me, and a client_outdated build needs the update most.
            if (IsSignedIn && IsDue(_lastStoreCheck, StoreCheckInterval))
            {
                await CheckAppUpdateAsync().ConfigureAwait(true);
            }

            await RestedXp.RefreshSessionAsync().ConfigureAwait(true);
            if (DateTimeOffset.Now - _lastGuideCheck >= _nextGuideCheckDue)
            {
                await CheckGuidesAsync().ConfigureAwait(true);
            }

            ResolveApiRetry("background-pass");
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            ReportFailure(ex, "background-pass", RunBackgroundPassAsync);
            return false;
        }
        finally
        {
            _isChecking = false;
            BackgroundPassCompleted?.Invoke();
        }
    }

    // A Store update restarts every copy at once, so each copy stretches its intervals by its own 0 to 20% to fall out of step.
    private bool IsDue(DateTimeOffset last, TimeSpan interval) => DateTimeOffset.Now - last >= interval * _intervalJitter;

    private void UpdateLastCheckedText()
    {
        var elapsed = DateTimeOffset.Now - _lastPass;
        LastCheckedRelative = true switch
        {
            _ when _lastPass == default => "not checked yet",
            _ when elapsed < TimeSpan.FromMinutes(1) => "just now",
            _ when elapsed < TimeSpan.FromMinutes(60) =>
                $"{(int)elapsed.TotalMinutes} minute{((int)elapsed.TotalMinutes == 1 ? "" : "s")} ago",
            _ => $"{(int)elapsed.TotalHours} hour{((int)elapsed.TotalHours == 1 ? "" : "s")} ago",
        };
    }

    private async Task<bool> EnsureAuthorizedForActionAsync(CancellationToken cancellationToken) =>
        await RecheckForActionAsync(cancellationToken).ConfigureAwait(true) == AuthCheckResult.Authorized;

    private async Task<bool> EnsureAuthorizedForAddonAsync(string flavourPath, ManagedAddon addon, CancellationToken cancellationToken)
    {
        var result = DateTimeOffset.Now - _authorizedAt < AuthorizationReuse
            ? AuthCheckResult.Authorized
            : await RecheckForActionAsync(cancellationToken).ConfigureAwait(true);
        return Failure != GateFailure.ClientOutdated
            && Installs.FirstOrDefault(install => install.FlavourPath == flavourPath) is { } install
            && AddonsFor(install.Install).Any(visible => string.Equals(visible.Id, addon.Id, StringComparison.OrdinalIgnoreCase))
            && (result == AuthCheckResult.Authorized
                || (result == AuthCheckResult.Unreachable && AddonCatalogue.UpdatesWhileUnreachable(_addonCatalogue, addon.Id)));
    }

    private Task<AuthCheckResult> RecheckForActionAsync(CancellationToken cancellationToken) =>
        _actionAuthorization is { IsCompleted: false } inFlight
            ? inFlight
            : _actionAuthorization = RecheckAuthorizationAsync(cancellationToken);

    private async Task<AuthCheckResult> RecheckAuthorizationAsync(CancellationToken cancellationToken)
    {
        _lastAuthCheck = DateTimeOffset.Now;
        _authorizedAt = default;
        try
        {
            var me = await _stewardClient.GetMeAsync(cancellationToken).ConfigureAwait(true);
            var features = StewardClient.EffectiveFeatures(me);
            if (!StewardClient.IsAuthorizing(features))
            {
                _logger.Info($"/api/me recheck: not authorized, {features.Count} feature(s) held");
                SignOutTo(GateFailure.NotAuthorized);
                return AuthCheckResult.NotAuthorized;
            }

            var storedGuildId = _stateStore.Load().GuildId;
            var guild = me.ResolveGuild(storedGuildId);
            _guildId = guild?.Id;
            var previousPushTargets = CharacterPushTargetsKey();
            _meGuilds = me.Guilds;

            var previousFeatures = new HashSet<string>(_features, StringComparer.Ordinal);
            var wasCurseForgeEnabled = IsCurseForgeEnabled;
            var previousRole = Role;
            var previousUserId = _userId;
            _features.Clear();
            _features.UnionWith(features);
            UpdateGuildFeatures();
            var previousCatalogue = _addonCatalogue;
            var catalogueChanged = SetAddonCatalogue(me.Addons);
            SaveRetiredAddons(me.RetiredAddons);
            TrackLostAccess(previousCatalogue, me.Addons);
            ShowRetiredAddons();
            if (catalogueChanged || !previousFeatures.SetEquals(_features))
            {
                ReconcileFeatureGating();
            }

            if (catalogueChanged || wasCurseForgeEnabled != IsCurseForgeEnabled)
            {
                foreach (var install in Installs)
                {
                    _ = install.RescanLocalAsync();
                }
            }

            UserName = IsScreenshot ? ScreenshotPreview.UserName : me.User.Name;
            UserHandle = !IsScreenshot && me.User.Username is { Length: > 0 } u ? $"@{u}" : null;
            Role = me.User.Role;
            _userId = me.User.Id;
            if (previousUserId != _userId)
            {
                _addonUpdater.ManifestCache.Clear();
            }

            AvatarUri = !IsScreenshot && Uri.TryCreate(me.User.AvatarUrl, UriKind.Absolute, out var avatar) ? avatar : null;
            IsAuthorized = true;
            EvaluateCurseForgeDefaultHandlerAsync().LogFailures(_logger, "CurseForge link handler check");
            SetGuilds(me.Guilds, guild);
            RunGuildPromptAsync().LogFailures(_logger, "Guild prompt");
            if (Failure != GateFailure.ClientOutdated)
            {
                StatusMessage = null;
                Failure = GateFailure.None;
            }

            ResolveApiRetry("me");

            // Client-side gate only: Steward API does not restrict who can fetch the unstable manifest.
            IsGlobalAdmin = StewardClient.IsGlobalAdmin(me);

            if (!HasStewardFeature
                && (!previousFeatures.SetEquals(_features) || previousRole != Role || previousUserId != _userId))
            {
                QueueGuildPull();
            }

            PropagateAuthorized();
            UpdateEventStream();
            UpdateAccessEventStream();
            if (previousPushTargets != CharacterPushTargetsKey())
            {
                _characterRowsGuildId = null;
                SyncCharacterSyncRows();
                OnPropertyChanged(nameof(CanPushCharacters));
                OnPropertyChanged(nameof(SyncVisibility));
                SavedVariablesWrittenAsync().LogFailures(_logger, "Pushing saved variables");
            }

            if (_journeyUploader.IsBlocked || !previousFeatures.SetEquals(_features) || previousPushTargets != CharacterPushTargetsKey())
            {
                _journeyUploader.Unblock();
                QueueJourneyUpload();
            }

            _authorizedAt = DateTimeOffset.Now;
            _logger.Info($"/api/me recheck: authorized, role={Role}, {_features.Count} feature(s)");
            return AuthCheckResult.Authorized;
        }
        catch (SessionExpiredException)
        {
            _logger.Info("/api/me recheck: 401, session expired");
            SignOutTo(GateFailure.SessionExpired);
            return AuthCheckResult.SessionExpired;
        }
        catch (ClientOutdatedException ex)
        {
            EnterClientOutdated(ex.Message);
            return AuthCheckResult.ClientOutdated;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.Warn(ex, "/api/me recheck: Steward API unreachable");
            if (Failure != GateFailure.ClientOutdated)
            {
                Failure = GateFailure.Unreachable;
                ReportFailure(ex, "me", async () => await RecheckAuthorizationAsync(CancellationToken.None).ConfigureAwait(true) == AuthCheckResult.Authorized);
            }

            PropagateAuthorized();
            UpdateEventStream();
            UpdateAccessEventStream();
            return AuthCheckResult.Unreachable;
        }
    }

    private void SignOutTo(GateFailure failure)
    {
        QueueRevokedRemovals();
        var installs = Installs.Select(install => install.Install).ToList();
        var signedOut = SyncPayload.SignedOut(_lastSync, DateTimeOffset.Now, HasStewardFeature);
        _sessionService.ClearSession();
        _addonUpdater.ManifestCache.Clear();
        SetAddonCatalogue(null);
        ResetInstalls();
        IsAuthorized = false;
        IsGlobalAdmin = false;
        UserName = null;
        UserHandle = null;
        Role = null;
        _userId = null;
        AvatarUri = null;
        _guildId = null;
        SetGuilds([], null);
        _apiRetries.Clear();
        FinishApiRetries();
        StatusMessage = null;
        IsSignedIn = false;
        Failure = failure;
        EvaluateCurseForgeDefaultHandlerAsync().LogFailures(_logger, "CurseForge link handler check");
        if (signedOut is not null)
        {
            WriteSignedOutSyncFilesAsync(installs, signedOut).LogFailures(_logger, "Writing the signed-out StewardSync.lua");
        }

        PropagateAuthorized();
        UpdateEventStream();
        UpdateAccessEventStream();
        RemoveLostAccessAddons();
    }

    private void ResetInstalls()
    {
        _recheckTimer?.Stop();
        _authorizedAt = default;
        _installsGeneration++;
        _startInstallsDiscovered = false;
        DisposeInstalls();
        _status.Clear();
        _releases.Clear();
        _features.Clear();
        _guildFeatures.Clear();
        _meGuilds = [];
        _lastDirectorySync = default;
        _lastSync = null;
        _lastSyncGuild = null;
        _lastSyncFailure = null;
        OnPropertyChanged(nameof(IsCurseForgeEnabled));
        OnPropertyChanged(nameof(CurseForgeSettingVisibility));
        OnPropertyChanged(nameof(RestedXpSettingVisibility));
        OnPropertyChanged(nameof(GetAddonsVisibility));
    }

    private void PropagateAuthorized()
    {
        foreach (var install in Installs)
        {
            install.SetIsAdmin(IsAdminFor);
        }

        ApplyChannelStatus();
    }

    private enum AuthCheckResult
    {
        Authorized,
        NotAuthorized,
        SessionExpired,
        Unreachable,
        ClientOutdated,
    }
}
