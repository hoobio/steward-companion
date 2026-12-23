using System.Globalization;
using System.Net;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Steward.App.Services;
using Steward.Core;
using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Steward.App.ViewModels;

public enum AddonRowState
{
    NoReleases,
    Missing,
    UpdateAvailable,
    Current,
    Updating,
    Failed,
}

public enum AddonRowStatus
{
    UpdateAvailable,
    Updating,
    Switch,
    Failed,
    NotInstalled,
    UpToDate,
    NoReleases,
    Ignored,
    Hidden,
    Local,
}

public sealed partial class AddonRowViewModel : ObservableObject, IAddonTableRow
{
    private static readonly string[] DerivedNames =
    [
        nameof(State),
        nameof(HasUpdateAvailable),
        nameof(IsInstalled),
        nameof(HasNoReleases),
        nameof(IsPendingUpdate),
        nameof(ActionLabel),
        nameof(ActionStyle),
        nameof(InstalledRunText),
        nameof(NotInstalledRunText),
        nameof(VersionPairTip),
        nameof(VersionButtonTip),
        nameof(InstalledVersionShort),
        nameof(AvailableVersionShort),
        nameof(ReleasedText),
        nameof(ReleasedTip),
        nameof(NewVersionBrush),
        nameof(VersionPairVisibility),
        nameof(WideVersionPairVisibility),
        nameof(StackedVersionPairVisibility),
        nameof(ReleasedVisibility),
        nameof(CurrentVersionVisibility),
        nameof(NoReleasesVisibility),
        nameof(UpdatingVisibility),
        nameof(FailedVisibility),
        nameof(FailedMessageVisibility),
        nameof(ChannelChipVisibility),
        nameof(SingleChannelVisibility),
        nameof(SingleChannelTip),
        nameof(NoChannelVisibility),
        nameof(ActionVisibility),
        nameof(UpToDateVisibility),
        nameof(IgnoredStatusVisibility),
        nameof(IgnoredUpdateVisibility),
        nameof(Status),
        nameof(StatusRank),
        nameof(StatusText),
        nameof(StatusBrush),
        nameof(StatusTextVisibility),
        nameof(Changelog),
        nameof(HasChangelog),
        nameof(ChangelogTitle),
        nameof(VersionCellTip),
        nameof(HasVersionCellTip),
        nameof(CompactChannelChipVisibility),
        nameof(CompactSingleChannelVisibility),
        nameof(NoticeVisibility),
        nameof(OverflowVisibility),
        nameof(IgnoreVisibility),
        nameof(IgnoreLabel),
        nameof(ReleaseActionsVisibility),
        nameof(InstalledActionsVisibility),
        nameof(SettingsVisibility),
        nameof(UninstallVisibility),
        nameof(UnmanageVisibility),
        nameof(UninstallErrorVisibility),
        nameof(OutOfDateVisibility),
        nameof(CanAutoApply),
        nameof(HideLabel),
        nameof(HideVisibility),
        nameof(HiddenPillVisibility),
        nameof(RestedXpSignInVisibility),
        nameof(ExtraFolders),
        nameof(ExtraFoldersText),
        nameof(ExtraFoldersVisibility),
        nameof(IsDistributable),
        nameof(HasChildren),
    ];

    private static readonly string[] ChildTriggers =
    [
        nameof(IsBusy),
        nameof(IsRemoving),
        nameof(InstalledVersion),
        nameof(AvailableVersion),
        nameof(Channel),
        nameof(HasFailed),
        nameof(UpdateProgress),
        nameof(IsInstallGated),
        nameof(IsHidden),
        nameof(IsIgnored),
        nameof(IsDistributable),
        nameof(IsOffered),
    ];

    private IReadOnlyList<AddonRowViewModel> _children = [];

    private readonly WowInstall _install;
    private readonly ManagedAddon _addon;
    private readonly AddonUpdater _updater;
    private readonly AppStateStore _stateStore;
    private readonly Func<CancellationToken, Task<bool>> _ensureAuthorized;
    private readonly Action<string> _changeChannelRequested;
    private readonly Func<string, string, string?, Task<bool>> _confirmUninstall;
    private readonly Func<IReadOnlyList<AddonRowViewModel>, IReadOnlyList<AddonRowViewModel>> _dependants;
    private readonly Action<IReadOnlyList<AddonRowViewModel>> _uninstalled;
    private readonly Func<string, string?> _outOfDateTip;
    private readonly Func<string, WowInstall, Task> _afterStewardInstalled;
    private readonly Action? _unmanage;
    private readonly Func<ManagedAddon, string, AddonRelease, Action<string>, IProgress<double>, Task> _installRequirements;
    private readonly Func<IReadOnlyList<string>> _foreignFolders;
    private readonly Action<AddonRowViewModel> _openSettings;
    private readonly IUiPlatform _platform;
    private readonly ILogger _logger;

    private AddonChannelStatus? _status;
    private InstalledAddonRecord? _record;
    private IReadOnlyList<ChangelogBlock> _changelog = [];
    private int _lastUpdatedGeneration;
    private int _transientFailures;
    private DateTimeOffset _retryAt;

    public object Icon { get; }

    public AddonRowViewModel(
        WowInstall install,
        ManagedAddon addon,
        AddonUpdater updater,
        AppStateStore stateStore,
        Func<CancellationToken, Task<bool>> ensureAuthorized,
        Action<string> changeChannelRequested,
        Func<string, string, string?, Task<bool>> confirmUninstall,
        Func<IReadOnlyList<AddonRowViewModel>, IReadOnlyList<AddonRowViewModel>> dependants,
        Action<IReadOnlyList<AddonRowViewModel>> uninstalled,
        Func<string, string?> outOfDateTip,
        Func<string, WowInstall, Task> afterStewardInstalled,
        Action? unmanage,
        Func<ManagedAddon, string, AddonRelease, Action<string>, IProgress<double>, Task> installRequirements,
        Func<IReadOnlyList<string>> foreignFolders,
        Action<AddonRowViewModel> openSettings,
        IUiPlatform platform,
        ILogger logger)
    {
        _openSettings = openSettings;
        _platform = platform;
        _logger = logger;
        _foreignFolders = foreignFolders;
        _unmanage = unmanage;
        _installRequirements = installRequirements;
        _install = install;
        _addon = addon;
        _updater = updater;
        _stateStore = stateStore;
        _ensureAuthorized = ensureAuthorized;
        _changeChannelRequested = changeChannelRequested;
        _confirmUninstall = confirmUninstall;
        _dependants = dependants;
        _uninstalled = uninstalled;
        _outOfDateTip = outOfDateTip;
        _afterStewardInstalled = afterStewardInstalled;
        Icon = ManifestIcon.For(platform, addon);
        InitialsColor = InitialsTile.Color(addon.FolderName);
        var state = stateStore.Load();
        IsHidden = state.HiddenAddons.Contains(addon.Id, StringComparer.OrdinalIgnoreCase);
        IsIgnored = state.IgnoredAddons.Contains(Key, StringComparer.OrdinalIgnoreCase);
        IsOffered = AddonGroups.IsOffered(state, Key);
        ApplyInstalled(InstalledGeneration, ReadInstalled(state));
    }

    public string Initials => InitialsTile.Text(DisplayName);

    public uint InitialsColor { get; }

    [ObservableProperty]
    public partial object? FallbackIcon { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ManifestIconVisibility))]
    public partial bool ManifestIconFailed { get; set; }

    public bool ManifestIconVisibility => !ManifestIconFailed;

    partial void OnManifestIconFailedChanged(bool value) => LoadFallbackIconAsync().LogFailures(_logger, $"Fallback icon load for {_addon.Id}");

    private async Task LoadFallbackIconAsync() =>
        FallbackIcon = await LocalAddonIcon.LoadAsync(_platform, _install.AddOnsPath, _addon.FolderName, _logger).ConfigureAwait(true);

    public string AddonId => _addon.Id;

    public string HiddenId => _addon.Id;

    public string DisplayName => _addon.DisplayName;

    public string FolderName => _addon.FolderName;

    public IReadOnlyList<FolderEntry> ExtraFolders =>
    [
        .. (_addon.Folders ?? _status?.Release?.Folders ?? []).Union(Record?.Folders ?? [], StringComparer.OrdinalIgnoreCase)
            .Where(folder => !string.Equals(folder, FolderName, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(folder => new FolderEntry(_install.AddOnsPath, folder, TocFile.InterfaceNumber(_install.ClientVersion))),
        .. _children.Select(child => new FolderEntry(_install.AddOnsPath, child.FolderName, TocFile.InterfaceNumber(_install.ClientVersion), child.ChangelogTitle, Changelogs.For(child._status?.Release), child._addon.Notice, child.Channel, child.ShowsReleased ? child.ReleasedText : null, child.ReleasedTip)),
    ];

    public string ExtraFoldersText => FolderEntry.Summary(ExtraFolders.Count);

    public bool ExtraFoldersVisibility => ExtraFolders.Count > 0;

    public bool IsFolded { get; set; }

    public bool HasChild(AddonRowViewModel row) => _children.Contains(row);

    public IReadOnlyList<AddonRowViewModel> Children => _children;

    public bool HasChildren => _children.Count > 0;

    public bool IsSubAddon => _addon.Parent is not null;

    [ObservableProperty]
    public partial bool IsOffered { get; internal set; }

    partial void OnIsOfferedChanged(bool value) => NotifyDerived();

    [ObservableProperty]
    public partial bool IsInstallGated { get; set; }

    public void SetChildren(IReadOnlyList<AddonRowViewModel> children)
    {
        foreach (var child in _children)
        {
            child.PropertyChanged -= OnChildPropertyChanged;
        }

        _children = children;
        foreach (var child in _children)
        {
            child.PropertyChanged += OnChildPropertyChanged;
        }

        NotifyDerived();
    }

    private void OnChildPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not AddonRowViewModel child || e.PropertyName is null || !ChildTriggers.Contains(e.PropertyName))
        {
            return;
        }

        if (e.PropertyName == nameof(UpdateProgress) && child.IsBusy)
        {
            UpdateProgress = child.UpdateProgress;
            return;
        }

        if (e.PropertyName == nameof(AvailableVersion) && HasFailed)
        {
            HasFailed = false;
            StatusMessage = null;
        }

        NotifyDerived();
    }

    private bool IsGroupBusy => IsBusy || _children.Any(child => child.IsBusy);

    public bool IsDistributable => _status?.Release?.Distributable ?? true;

    public string Source => _addon.DisplaySource;

    public string? NoticeTip => _addon.Notice?.Text;

    public string NoticeGlyph => Glyphs.Notice(_addon.Notice);

    public bool RowNoticeVisibility => !string.IsNullOrEmpty(_addon.Notice?.Text);

    public string InstalledRunText => InstalledVersionShort ?? "";

    public string NotInstalledRunText => IsInstalled ? "" : "Not installed";

    public string VersionPairTip => $"{InstalledVersion ?? "Not installed"} → {AvailableVersion}";

    public string? InstalledVersionShort => ShortVersion(InstalledVersion);

    public string? AvailableVersionShort => ShortVersion(AvailableVersion);

    private string? ShortVersion(string? version) => VersionLabel.For(version, FolderName);

    public string VersionButtonTip => string.Join("\n", new[] { InstalledVersion, AvailableVersion }
        .Where(version => version is not null && version != ShortVersion(version)).Distinct().Append("Changelog"));

    [ObservableProperty]
    public partial string? Channel { get; set; }

    [ObservableProperty]
    public partial string? InstalledVersion { get; set; }

    [ObservableProperty]
    public partial string? AvailableVersion { get; set; }

    [ObservableProperty]
    public partial bool IsAdmin { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText))]
    public partial double UpdateProgress { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsRemoving { get; private set; }

    [ObservableProperty]
    public partial bool HasFailed { get; set; }

    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFailureDetail))]
    public partial string? FailureDetail { get; set; }

    public bool HasFailureDetail => !string.IsNullOrEmpty(FailureDetail);

    [ObservableProperty]
    public partial bool IsHidden { get; set; }

    [ObservableProperty]
    public partial bool IsIgnored { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RestedXpSignInVisibility), nameof(StatusTextVisibility), nameof(UpToDateVisibility))]
    public partial bool NeedsRestedXpSignIn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RestedXpSignInVisibility), nameof(StatusTextVisibility), nameof(UpToDateVisibility))]
    public partial bool HasGuidesFeature { get; set; }

    public Action? RestedXpSignInRequested { get; set; }

    public bool RestedXpSignInVisibility =>
        NeedsRestedXpSignIn && IsInstalled && !IsHidden && HasGuidesFeature
        && !ActionVisibility && State != AddonRowState.Failed;

    public bool CanAutoApply => IsAdmin && IsDistributable
        && (State is AddonRowState.UpdateAvailable or AddonRowState.Missing || IsRetryDue)
        && (IsInstalled ? HasUpdateAvailable : _addon.AutoInstall && !IsOffered);

    private bool IsRetryDue => State == AddonRowState.Failed && _transientFailures > 0 && DateTimeOffset.Now >= _retryAt;

    public bool HasUpdateAvailable => AddonGroups.NeedsUpdate(
        HasOwnUpdate, IsInstalled, RolledUpChildren.Select(child => (child.IsInstalled, child.HasOwnUpdate)));

    private IEnumerable<AddonRowViewModel> RolledUpChildren =>
        _children.Where(child => !child.IsInstallGated && AddonGroups.IsRolledUp(child.IsDistributable, child.IsHidden, child.IsIgnored, child.IsInstalled, child.IsOffered));

    private bool HasOwnUpdate =>
        _status?.Release is { } release && Channel is not null && TocFile.HasUpdate(release.Version, InstalledVersion);

    private IEnumerable<AddonRowViewModel> ChildrenNeedingInstall =>
        RolledUpChildren.Where(child => child.HasOwnUpdate && !child.IsBusy);

    public bool IsPendingUpdate => !IsHidden && !IsIgnored && IsDistributable && State == AddonRowState.UpdateAvailable;

    public bool IsInstalled => InstalledVersion is not null;

    public bool HasNoReleases => _status is { Channel: null };

    private bool HasRelease => _status?.Release is not null;

    private bool IsIgnoredUpdate => IsIgnored && State == AddonRowState.UpdateAvailable;

    public AddonRowState State => true switch
    {
        _ when IsGroupBusy => AddonRowState.Updating,
        _ when HasFailed => AddonRowState.Failed,
        _ when HasNoReleases => AddonRowState.NoReleases,
        _ when !IsInstalled => AddonRowState.Missing,
        _ when HasUpdateAvailable => AddonRowState.UpdateAvailable,
        _ => AddonRowState.Current,
    };

    public string ActionLabel => true switch
    {
        _ when IsRemoving => "Uninstalling",
        _ when IsGroupBusy => "Updating",
        _ when !IsDistributable => $"{(State == AddonRowState.Missing ? "Get" : "Update")} on {Source}",
        _ when State == AddonRowState.Missing => "Install",
        _ when RecordedChannelDiffers && Channel is { } channel => $"Switch to {channel}",
        _ => "Update",
    };

    public string ActionStyle => State == AddonRowState.Missing ? "DefaultButtonStyle" : "AccentButtonStyle";

    public string ProgressText => UpdateProgress.ToString("P0", CultureInfo.CurrentCulture);

    public DateTimeOffset? ReleasedAt => _status?.Release?.Released is { } released && released != default ? released : null;

    private DateTimeOffset? UpdatedAfterRelease =>
        !ShowsVersionPair && LastUpdated is { } updated && ReleasedAt is { } released && updated > released ? updated : null;

    public string ReleasedText => (UpdatedAfterRelease, ReleasedAt) switch
    {
        ({ } updated, _) => $"Updated {RelativeTime.Describe(updated, DateTimeOffset.Now)}",
        (_, { } released) => $"Released {RelativeTime.Describe(released, DateTimeOffset.Now)}",
        _ => "",
    };

    private static string? Local(DateTimeOffset? at) => at?.ToLocalTime().ToString("f", CultureInfo.CurrentCulture);

    public string ReleasedTip =>
        string.Join("\n", new[] { ReleasedAt is { } released ? $"Released {Local(released)}" : null, LastUpdated is { } updated ? $"Updated {Local(updated)}" : null }
            .Where(line => line is not null));

    public string NewVersionBrush => IsIgnoredUpdate ? "TextFillColorTertiaryBrush" : "AvailableVersionBrush";

    private bool ShowsVersionPair =>
        State == AddonRowState.Missing || (State is AddonRowState.UpdateAvailable or AddonRowState.Failed && HasOwnUpdate);

    public bool VersionPairVisibility => ShowsVersionPair;

    private bool IsStacked => IsVersionStacked && ShowsVersionPair;

    public bool WideVersionPairVisibility => ShowsVersionPair && !IsStacked;

    public bool StackedVersionPairVisibility => IsStacked;

    private bool ShowsReleased => ReleasedAt is not null && State != AddonRowState.NoReleases;

    public bool ReleasedVisibility => ShowsReleased && !IsCompact && !IsStacked;

    public bool CurrentVersionVisibility => State == AddonRowState.Current || (State is AddonRowState.UpdateAvailable or AddonRowState.Failed && !HasOwnUpdate);

    public bool NoReleasesVisibility => State == AddonRowState.NoReleases;

    public bool UpdatingVisibility => State == AddonRowState.Updating;

    public bool FailedVisibility => State == AddonRowState.Failed;

    public bool FailedMessageVisibility => State == AddonRowState.Failed && !string.IsNullOrEmpty(StatusMessage);

    private bool HasChannelChoice => Channel is not null && _status!.Releases.Count(release => release.Value is not null) > 1;

    public bool ChannelChipVisibility => HasChannelChoice;

    public bool SingleChannelVisibility => Channel is not null && !HasChannelChoice;

    public string SingleChannelTip => $"Only {Channel} builds are published for {DisplayName}.";

    public bool NoChannelVisibility => Channel is null;

    public bool ActionVisibility =>
        !IsHidden && IsAdmin && (State == AddonRowState.Missing || (!IsIgnored && State == AddonRowState.UpdateAvailable));

    public AddonRowStatus Status => true switch
    {
        _ when IsGroupBusy => AddonRowStatus.Updating,
        _ when HasFailed => AddonRowStatus.Failed,
        _ when IsHidden => AddonRowStatus.Hidden,
        _ when IsIgnored && State is AddonRowState.UpdateAvailable or AddonRowState.Current => AddonRowStatus.Ignored,
        _ => State switch
        {
            AddonRowState.Missing => AddonRowStatus.NotInstalled,
            AddonRowState.NoReleases => AddonRowStatus.NoReleases,
            AddonRowState.UpdateAvailable => RecordedChannelDiffers ? AddonRowStatus.Switch : AddonRowStatus.UpdateAvailable,
            _ => AddonRowStatus.UpToDate,
        },
    };

    public int StatusRank => (int)Status;

    public string StatusText => Status switch
    {
        AddonRowStatus.UpdateAvailable => "Update available",
        AddonRowStatus.Switch => $"Switch to {Channel} pending",
        AddonRowStatus.Updating => IsRemoving ? "Uninstalling" : "Updating",
        AddonRowStatus.Failed => "Failed",
        AddonRowStatus.NotInstalled => "Not installed",
        _ => "-",
    };

    public string StatusBrush => Status switch
    {
        AddonRowStatus.UpdateAvailable or AddonRowStatus.Switch => "AvailableVersionBrush",
        AddonRowStatus.Updating => "TextFillColorSecondaryBrush",
        AddonRowStatus.Failed => "SystemFillColorCriticalBrush",
        _ => "TextFillColorTertiaryBrush",
    };

    private bool ShowsActionButton =>
        ActionVisibility || RestedXpSignInVisibility || State == AddonRowState.Failed;

    public bool StatusTextVisibility =>
        !ShowsActionButton && Status is not (AddonRowStatus.UpToDate or AddonRowStatus.Ignored or AddonRowStatus.Hidden);

    public bool UpToDateVisibility => !ShowsActionButton && Status == AddonRowStatus.UpToDate;

    public bool IgnoredStatusVisibility => Status == AddonRowStatus.Ignored;

    public bool IgnoredUpdateVisibility => Status == AddonRowStatus.Ignored && IsIgnoredUpdate;

    public IReadOnlyList<ChangelogBlock> Changelog => _changelog;

    private IReadOnlyList<ChangelogBlock> CombineChangelog() =>
        Changelogs.Combine(
            (_status?.Release, HasOwnUpdate),
            [.. _children.Where(child => child.IsInstalled || !child.IsOffered).Select(child => (child.DisplayName, child._status?.Release, child.HasOwnUpdate && RolledUpChildren.Contains(child)))]);

    public bool HasChangelog =>
        Changelog.Count > 0 && (VersionPairVisibility || CurrentVersionVisibility);

    public string ChangelogTitle => $"{DisplayName} {AvailableVersionShort}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReleasedText), nameof(ReleasedTip), nameof(VersionCellTip), nameof(HasVersionCellTip))]
    public partial DateTimeOffset? LastUpdated { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VersionCellTip), nameof(HasVersionCellTip))]
    public partial string? VersionTip { get; private set; }

    [ObservableProperty]
    public partial bool IsCompact { get; set; }

    [ObservableProperty]
    public partial SearchMatch? NameMatch { get; set; }

    [ObservableProperty]
    public partial bool IsVersionStacked { get; set; }

    private string? TipChannelLine => IsCompact && IsStacked && Channel is not null
        ? HasChannelChoice ? $"{Channel} channel" : SingleChannelTip
        : null;

    public string? VersionCellTip =>
        string.Join("\n", new[] { VersionTip, (IsCompact || IsStacked) && ShowsReleased ? $"{ReleasedText} ({Local(UpdatedAfterRelease ?? ReleasedAt)})" : null, TipChannelLine }
            .Where(line => !string.IsNullOrEmpty(line))) is { Length: > 0 } tip ? tip : null;

    public bool HasVersionCellTip => VersionCellTip is not null;

    public bool CompactChannelChipVisibility => IsCompact && !IsStacked && HasChannelChoice;

    public bool CompactSingleChannelVisibility => IsCompact && !IsStacked && Channel is not null && !HasChannelChoice;

    public bool NoticeVisibility =>
        State != AddonRowState.Failed && !string.IsNullOrEmpty(StatusMessage);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OutOfDateVisibility))]
    public partial string? OutOfDateTip { get; private set; }

    public bool OutOfDateVisibility => OutOfDateTip is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UninstallErrorVisibility))]
    public partial string? UninstallError { get; private set; }

    public bool UninstallErrorVisibility => UninstallError is not null && State != AddonRowState.Failed;

    public bool UninstallVisibility => IsInstalled && !IsGroupBusy && (!_addon.AutoInstall || IsSubAddon);

    public ManagedAddon Addon => _addon;

    public IReadOnlyList<AddonRequirement> Requirements => AddonRequirements.Of(_addon, _status?.Release, Record);

    [ObservableProperty]
    public partial string? RequiredBy { get; set; }

    partial void OnRequiredByChanged(string? value) => NotifyDerived();

    private bool CanIgnoreOrHide => !_addon.AutoInstall && RequiredBy is null;

    public bool IgnoreVisibility => (CanIgnoreOrHide || IsIgnored) && (IsIgnored || (IsInstalled && HasRelease));

    public string IgnoreLabel => IsIgnored ? "Resume updates" : "Ignore updates";

    public bool HideVisibility => CanIgnoreOrHide;

    public bool UnmanageVisibility => _unmanage is not null && IsInstalled && !IsBusy;

    public string HideLabel => IsHidden ? "Show addon" : "Hide addon";

    public bool ReleaseActionsVisibility => IsInstalled && HasRelease && IsDistributable;

    public bool InstalledActionsVisibility => IsInstalled;

    public bool SettingsVisibility => AddonSettingsViewModel.IsSettingsAddon(this);

    public bool OverflowVisibility => CanIgnoreOrHide || IsInstalled || HasChannelChoice;

    public bool HiddenPillVisibility => Status == AddonRowStatus.Hidden;

    private bool RecordedChannelDiffers =>
        Record is { } record && Channel is not null && !string.Equals(record.Channel, Channel, StringComparison.OrdinalIgnoreCase);

    internal string Key => AppStateStore.Key(_install.FlavourPath, _addon.Id);

    private InstalledAddonRecord? Record => _record;

    private string AddonFolderPath => Path.Combine(_install.AddOnsPath, _addon.FolderName);

    private string TocPath => (Directory.Exists(AddonFolderPath) ? LocalAddons.TopLevelToc(AddonFolderPath, _addon.FolderName, TocFile.InterfaceNumber(_install.ClientVersion)) : null)
        ?? Path.Combine(AddonFolderPath, $"{_addon.FolderName}.toc");

    internal sealed record InstalledFiles(InstalledAddonRecord? Record, string? Version, string? OutOfDateTip);

    internal int InstalledGeneration { get; private set; }

    internal InstalledFiles ReadInstalled(AppState state)
    {
        var record = state.Installs.GetValueOrDefault(Key);
        var toc = TocPath;
        var version = (File.Exists(toc) ? record?.Version : null) ?? TocFile.ReadVersion(toc) ?? (_addon.IsCurseForge ? "unknown" : null);
        return new InstalledFiles(record, version, version is null ? null : _outOfDateTip(toc));
    }

    internal void ApplyInstalled(int generation, InstalledFiles files)
    {
        if (generation != InstalledGeneration)
        {
            return;
        }

        InstalledGeneration++;
        var recordChanged = !Equals(files.Record, _record);
        _record = files.Record;
        OutOfDateTip = files.OutOfDateTip;
        if (recordChanged && string.Equals(files.Version, InstalledVersion, StringComparison.Ordinal))
        {
            NotifyDerived();
        }

        InstalledVersion = files.Version;
        RefreshLastUpdatedAsync(files.Record).LogFailures(_logger, $"Last updated lookup for {_addon.Id}");
    }

    public async Task RefreshInstalledVersionAsync()
    {
        var generation = ++InstalledGeneration;
        ApplyInstalled(generation, await Task.Run(() => ReadInstalled(_stateStore.Load())).ConfigureAwait(true));
    }

    private async Task RefreshLastUpdatedAsync(InstalledAddonRecord? record)
    {
        var generation = ++_lastUpdatedGeneration;
        var at = record?.InstalledAt;
        if (at is null && InstalledVersion is not null)
        {
            at = await Task.Run(() => TocTime.LastWrite(_install.AddOnsPath, _addon.FolderName)).ConfigureAwait(true);
        }

        if (generation != _lastUpdatedGeneration)
        {
            return;
        }

        LastUpdated = at;
        VersionTip = TocTime.Describe(record is null ? "Installed" : "Updated", at);
    }

    public void Apply(AddonChannelStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);

        var unchanged = SameStatus(_status, status);
        var previousAvailable = AvailableVersion;
        _status = status;
        Channel = status.Channel;
        AvailableVersion = status.Release?.Version;
        if (!string.Equals(previousAvailable, AvailableVersion, StringComparison.Ordinal))
        {
            HasFailed = false;
        }

        StatusMessage = status.Channel is null ? null : status.Notice;
        if (unchanged)
        {
            OnPropertyChanged(nameof(ReleasedText));
            OnPropertyChanged(nameof(VersionCellTip));
            return;
        }

        NotifyDerived();
    }

    private static bool SameStatus(AddonChannelStatus? previous, AddonChannelStatus next) =>
        previous is not null
        && string.Equals(previous.Channel, next.Channel, StringComparison.Ordinal)
        && string.Equals(previous.Notice, next.Notice, StringComparison.Ordinal)
        && previous.Releases.Count == next.Releases.Count
        && previous.Releases.All(entry => next.Releases.TryGetValue(entry.Key, out var release) && SameRelease(entry.Value, release));

    private static bool SameRelease(AddonRelease? previous, AddonRelease? next) =>
        ReferenceEquals(previous, next)
        || (previous is not null && next is not null
            && JsonSerializer.Serialize(previous, CompanionJsonContext.Default.AddonRelease) == JsonSerializer.Serialize(next, CompanionJsonContext.Default.AddonRelease));

    partial void OnChannelChanged(string? value) => NotifyDerived();

    partial void OnInstalledVersionChanged(string? value) => NotifyDerived();

    partial void OnAvailableVersionChanged(string? value) => NotifyDerived();

    partial void OnIsAdminChanged(bool value) => NotifyDerived();

    partial void OnIsBusyChanged(bool value) => NotifyDerived();

    partial void OnIsRemovingChanged(bool value) => NotifyDerived();

    partial void OnHasFailedChanged(bool value)
    {
        if (!value)
        {
            FailureDetail = null;
        }

        NotifyDerived();
    }

    partial void OnStatusMessageChanged(string? value) => NotifyDerived();

    partial void OnIsHiddenChanged(bool value) => NotifyDerived();

    partial void OnIsIgnoredChanged(bool value) => NotifyDerived();

    partial void OnIsCompactChanged(bool value) => NotifyDerived();

    partial void OnIsVersionStackedChanged(bool value) => NotifyDerived();

    private void NotifyDerived()
    {
        _changelog = CombineChangelog();
        foreach (var name in DerivedNames)
        {
            OnPropertyChanged(name);
        }

        UpdateCommand.NotifyCanExecuteChanged();
        UninstallCommand.NotifyCanExecuteChanged();
    }

    private bool CanUpdate => !IsHidden && (!IsIgnored || !IsInstalled) && IsAdmin && HasUpdateAvailable;

    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private Task UpdateAsync() => RunGroupInstallAsync(HasOwnUpdate);

    [RelayCommand]
    private Task ReinstallAsync() => RunGroupInstallAsync(includeSelf: true);

    private async Task RunGroupInstallAsync(bool includeSelf)
    {
        if (includeSelf)
        {
            await InstallSelfAsync().ConfigureAwait(true);
            if (HasFailed || !IsInstalled)
            {
                return;
            }
        }
        else if (HasFailed)
        {
            HasFailed = false;
            StatusMessage = null;
        }

        foreach (var child in ChildrenNeedingInstall.ToList())
        {
            UpdateProgress = 0;
            await child.InstallSelfAsync().ConfigureAwait(true);
            if (child.HasFailed)
            {
                HasFailed = true;
                StatusMessage = $"{child.DisplayName}: {child.StatusMessage}";
                FailureDetail = child.FailureDetail;
                _transientFailures = child._transientFailures;
                _retryAt = child._retryAt;
                return;
            }
        }
    }

    private async Task InstallSelfAsync()
    {
        var release = _status?.Release;
        var channel = Channel;
        if (release is null || channel is null || IsBusy)
        {
            return;
        }

        if (!release.Distributable)
        {
            if (Uri.TryCreate(release.Website ?? _addon.Website, UriKind.Absolute, out var website) && website.Scheme == Uri.UriSchemeHttps)
            {
                ShellOpen.Open(website.AbsoluteUri);
            }

            return;
        }

        HasFailed = false;
        StatusMessage = null;
        UninstallError = null;
        IsBusy = true;
        InstalledGeneration++;
        UpdateProgress = 0;
        try
        {
            if (!await _ensureAuthorized(CancellationToken.None).ConfigureAwait(true))
            {
                RetryLater();
                HasFailed = true;
                StatusMessage = "Not authorised to update.";
                return;
            }

            var progress = new Progress<double>(value => UpdateProgress = value);
            var planned = await Task.Run(() => _updater.WithDirectRequiresAsync(_addon, channel, release, CancellationToken.None)).ConfigureAwait(true);
            await _installRequirements(_addon, channel, planned, text => StatusMessage = text, progress).ConfigureAwait(true);
            StatusMessage = null;
            UpdateProgress = 0;
            var foreignFolders = _foreignFolders();
            var (folders, installed) = await Task.Run(() => _updater.InstallRefetchingOn404Async(_addon, channel, planned, _install.AddOnsPath, progress, CancellationToken.None, foreignFolders))
                .ConfigureAwait(true);

            _stateStore.Update(state =>
            {
                state.Installs[Key] = new InstalledAddonRecord(installed.Version, channel, installed.Sha256, DateTimeOffset.Now, folders, installed.Requires);
                if (IsSubAddon)
                {
                    AddonGroups.Offer(state, Key);
                }

                return state;
            });
            _transientFailures = 0;
            IsOffered = IsSubAddon;
            await InGameIcon.EnsureAsync(_platform, _updater, _install.AddOnsPath, _addon, _logger).ConfigureAwait(true);

            await RefreshInstalledVersionAsync().ConfigureAwait(true);

            if (string.Equals(AddonId, StewardSavedVariables.AddonName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(AddonId, StewardGuidesAddon.AddonId, StringComparison.OrdinalIgnoreCase))
            {
                await _afterStewardInstalled(AddonId, _install).ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            if (IsTransient(ex))
            {
                RetryLater();
            }
            else
            {
                _transientFailures = 0;
            }

            _logger.Warn(ex, $"Update of {_addon.Id} in {_install.AddOnsPath} failed{(_transientFailures > 0 ? $", next automatic try from {_retryAt:HH:mm}" : "")}");
            HasFailed = true;
            StatusMessage = "Update failed.";
            FailureDetail = ex.ToString();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RetryLater()
    {
        _retryAt = DateTimeOffset.Now + (_transientFailures == 0 ? TimeSpan.Zero : TimeSpan.FromMinutes(Math.Min(1 << Math.Min(_transientFailures, 6), 60)));
        _transientFailures++;
    }

    internal static bool IsTransient(Exception ex) =>
        TransientHttp.IsRetryable(ex)
        || ex is HttpRequestException { StatusCode: HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests }
        || ex is IOException or UnauthorizedAccessException or OperationCanceledException;

    public Task EnsureInGameIconAsync() =>
        IsBusy || IsHidden || !IsInstalled ? Task.CompletedTask : InGameIcon.EnsureAsync(_platform, _updater, _install.AddOnsPath, _addon, _logger);

    private bool CanUninstall => !IsGroupBusy;

    private IEnumerable<string> OwnFolders(AppState state) =>
        AddonUpdater.InstallFolders(_addon, _status?.Release).Union(state.Installs.GetValueOrDefault(Key)?.Folders ?? [], StringComparer.OrdinalIgnoreCase);

    [RelayCommand(CanExecute = nameof(CanUninstall))]
    private async Task UninstallAsync()
    {
        try
        {
            UninstallPlan confirmed;
            var plan = PlanUninstall();
            do
            {
                confirmed = plan;
                if (!await ConfirmAsync(confirmed).ConfigureAwait(true))
                {
                    return;
                }

                UninstallError = null;
                await WaitUntilIdleAsync(confirmed.Removed).ConfigureAwait(true);
                plan = PlanUninstall();
            }
            while (plan.GrewFrom(confirmed));

            var removed = plan.Removed;
            foreach (var member in removed)
            {
                member.SetRemoving(true);
            }

            try
            {
                await RemoveAsync(plan).ConfigureAwait(true);
            }
            finally
            {
                foreach (var member in removed)
                {
                    member.SetRemoving(false);
                }
            }

            _uninstalled(removed);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, $"Uninstall of {_addon.Id} from {_install.AddOnsPath} failed");
            UninstallError = $"Uninstall failed: {ex.Message}";
        }
    }

    private sealed record UninstallPlan(IReadOnlyList<AddonRowViewModel> Dependants, IReadOnlyList<AddonRowViewModel> Removed, IReadOnlyList<string> Folders)
    {
        public bool GrewFrom(UninstallPlan confirmed) =>
            Removed.Except(confirmed.Removed).Any() || Folders.Except(confirmed.Folders, StringComparer.OrdinalIgnoreCase).Any();
    }

    private UninstallPlan PlanUninstall()
    {
        var state = _stateStore.Load();
        var members = _children.Where(child => child.IsInstalled).Prepend(this).ToList();
        var dependants = _dependants(members);
        var removed = members.Concat(dependants).ToList();
        var own = removed.SelectMany(member => member.OwnFolders(state)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var removable = SharedFolders.Removable(state, _install.FlavourPath, _install.AddOnsPath, [.. removed.Select(member => member.Key)], own);
        var folders = own
            .Where(folder => removable.Contains(folder, StringComparer.OrdinalIgnoreCase) ||removed.Any(member => string.Equals(member.FolderName, folder, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(folder => !string.Equals(folder, FolderName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return new UninstallPlan(dependants, removed, folders);
    }

    private Task<bool> ConfirmAsync(UninstallPlan plan)
    {
        var (dependants, _, folders) = plan;
        var described = folders.Count switch
        {
            0 => "no folders (another addon uses them)",
            1 => folders[0],
            _ => $"{folders[0]} and {folders.Count - 1} more folder{(folders.Count == 2 ? "" : "s")}",
        };
        var warning = dependants.Count == 0 ? null : $"This also uninstalls {Names(dependants)}, which need{(dependants.Count == 1 ? "s" : "")} {DisplayName}.";
        return _confirmUninstall(DisplayName, described, warning);
    }

    private async Task RemoveAsync(UninstallPlan plan)
    {
        var (dependants, removed, folders) = plan;
        await Task.Run(() => AddonUpdater.Uninstall(_install.AddOnsPath, folders, _logger)).ConfigureAwait(true);
        var offered = dependants.Prepend(this).Where(row => row.IsSubAddon).ToList();
        _stateStore.Update(state =>
        {
            state.ProviderAddons.GetValueOrDefault(_install.FlavourPath)?.RemoveAll(record =>
                !folders.Contains(record.FolderName, StringComparer.OrdinalIgnoreCase)
                && removed.Any(member => string.Equals(member.AddonId, record.Id, StringComparison.OrdinalIgnoreCase)));
            foreach (var member in removed)
            {
                state.Installs.Remove(member.Key);
                state.IgnoredAddons.RemoveAll(key => string.Equals(key, member.Key, StringComparison.OrdinalIgnoreCase));
            }

            foreach (var row in offered)
            {
                AddonGroups.Offer(state, row.Key);
            }

            foreach (var child in _children)
            {
                AddonGroups.Withdraw(state, child.Key);
            }

            return state;
        });
        foreach (var child in _children)
        {
            child.IsOffered = false;
        }

        foreach (var row in offered)
        {
            row.IsOffered = true;
        }

        foreach (var member in removed)
        {
            member.IsIgnored = false;
            member.HasFailed = false;
            member.StatusMessage = null;
            member.UninstallError = null;
        }

        await Task.WhenAll(removed.Select(member => member.RefreshInstalledVersionAsync())).ConfigureAwait(true);
    }

    private void SetRemoving(bool removing)
    {
        IsRemoving = removing;
        IsBusy = removing;
        InstalledGeneration++;
        UpdateProgress = 0;
    }

    private async Task WaitUntilIdleAsync(IReadOnlyList<AddonRowViewModel> rows)
    {
        while (rows.FirstOrDefault(row => row.IsGroupBusy) is { } busy)
        {
            var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (!busy.IsGroupBusy)
                {
                    idle.TrySetResult();
                }
            }

            busy.PropertyChanged += OnChanged;
            var previous = StatusMessage;
            var waiting = $"Uninstalling once {busy.DisplayName} finishes updating.";
            StatusMessage = waiting;
            try
            {
                await idle.Task.ConfigureAwait(true);
            }
            finally
            {
                busy.PropertyChanged -= OnChanged;
                if (StatusMessage == waiting)
                {
                    StatusMessage = previous;
                }
            }
        }
    }

    internal static string Names(IReadOnlyList<AddonRowViewModel> rows) =>
        rows.Count == 1 ? rows[0].DisplayName : $"{string.Join(", ", rows.Take(rows.Count - 1).Select(row => row.DisplayName))} and {rows[^1].DisplayName}";

    internal Task ReinstallRemovedAsync() => IsInstalled ? Task.CompletedTask : InstallSelfAsync();

    [RelayCommand]
    private void OpenFolder()
    {
        ShellOpen.Open(Directory.Exists(AddonFolderPath) ? AddonFolderPath : _install.AddOnsPath);
    }

    [RelayCommand]
    private void OpenSettings() => _openSettings(this);

    [RelayCommand]
    private void ChangeChannel() => _changeChannelRequested(IsFolded && _addon.Parent is { } parent ? parent : AddonId);

    [RelayCommand]
    private void Unmanage()
    {
        if (!IsBusy)
        {
            _unmanage?.Invoke();
        }
    }

    [RelayCommand]
    private void RestedXpSignIn() => RestedXpSignInRequested?.Invoke();

    [RelayCommand]
    private void ToggleHidden()
    {
        _stateStore.Update(state =>
        {
            if (IsHidden)
            {
                state.HiddenAddons.RemoveAll(id => string.Equals(id, AddonId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                state.HiddenAddons.Add(AddonId);
            }

            return state;
        });
        IsHidden = !IsHidden;
    }

    [RelayCommand]
    private void ToggleIgnored()
    {
        _stateStore.Update(state =>
        {
            if (IsIgnored)
            {
                state.IgnoredAddons.RemoveAll(key => string.Equals(key, Key, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                state.IgnoredAddons.Add(Key);
            }

            return state;
        });
        IsIgnored = !IsIgnored;
    }
}
