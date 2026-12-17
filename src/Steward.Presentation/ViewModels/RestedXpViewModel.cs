using System.Collections.ObjectModel;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Steward.App.Services;
using Steward.Core;

namespace Steward.App.ViewModels;

public enum GuideRowState
{
    None,
    InGame,
    Downloading,
    Written,
    Failed,
    NeedsNewerAddon,
    Unfinished,
    ChangedOnDisk,
}

public sealed partial class GuideRowViewModel : ObservableObject
{
    private static readonly string[] DerivedNames =
    [
        nameof(PillVisibility),
        nameof(PillText),
        nameof(PillBrush),
        nameof(RowBackground),
        nameof(ProgressVisibility),
        nameof(MessageVisibility),
        nameof(MessageText),
        nameof(MessageBrush),
        nameof(RetryVisibility),
        nameof(UpdatedVisibility),
    ];

    private readonly RestedXpInstallViewModel _card;
    private readonly DateTimeOffset? _updatedAt;
    private readonly Uri? _imageUri;

    public GuideRowViewModel(RestedXpInstallViewModel card, string productName, Uri? imageUri, DateTimeOffset? updatedAt, bool isAllowed, IUiPlatform platform, bool isForced = false)
    {
        _card = card;
        _updatedAt = updatedAt;
        _imageUri = imageUri;
        ProductName = productName;
        Image = imageUri is null ? null : ManifestIcon.For(platform, $"restedxp-{productName}", imageUri);
        IsAllowed = isAllowed;
        IsForced = isForced;
    }

    public string ProductName { get; }

    public object? Image { get; }

    public double ImageOpacity => IsAllowed ? 1 : 0.4;

    public bool IsAllowed { get; }

    public bool IsForced { get; }

    public bool ForceVisibility => !IsAllowed;

    public bool StopForcingVisibility => IsForced;

    public bool Matches(string productName, Uri? imageUri, DateTimeOffset? updatedAt, bool isAllowed, bool isForced = false) =>
        ProductName == productName && _imageUri == imageUri && _updatedAt == updatedAt && IsAllowed == isAllowed && IsForced == isForced;

    public string? RowTooltip => IsAllowed ? null : $"{ProductName} is for another client. This install is {_card.DisplayName}.";

    public string UpdatedText => IsForced
        ? "Forced for this client"
        : !IsAllowed
        ? "Not for this client"
        : _updatedAt is { } at
            ? $"Updated {RelativeTime.Describe(at, DateTimeOffset.Now)}"
            : "Not published yet";

    public string UpdatedBrush => IsAllowed ? "TextFillColorSecondaryBrush" : "TextFillColorTertiaryBrush";

    public string NameBrush => IsAllowed ? "TextFillColorPrimaryBrush" : "TextFillColorTertiaryBrush";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial GuideRowState State { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MessageText))]
    public partial string? FailureText { get; set; }

    public bool PillVisibility => IsSelected && State != GuideRowState.None;

    public string PillText => State switch
    {
        GuideRowState.InGame => "Up to date",
        GuideRowState.Downloading => "Downloading",
        GuideRowState.Written => "Written · imports on next login or /reload",
        GuideRowState.Failed => "Failed",
        GuideRowState.NeedsNewerAddon => "Needs a newer guide",
        GuideRowState.Unfinished => "Not finished",
        GuideRowState.ChangedOnDisk => "Changed on disk",
        _ => string.Empty,
    };

    public string PillBrush => State switch
    {
        GuideRowState.InGame or GuideRowState.Written => "SystemFillColorSuccessBrush",
        GuideRowState.Downloading => "AccentTextFillColorPrimaryBrush",
        GuideRowState.NeedsNewerAddon or GuideRowState.Unfinished or GuideRowState.ChangedOnDisk => "SystemFillColorCautionBrush",
        GuideRowState.Failed => "SystemFillColorCriticalBrush",
        _ => "TextFillColorSecondaryBrush",
    };

    public string? RowBackground => !IsSelected ? null : State switch
    {
        GuideRowState.Downloading => "InfoTintBrush",
        GuideRowState.NeedsNewerAddon or GuideRowState.Unfinished or GuideRowState.ChangedOnDisk => "CautionTintBrush",
        GuideRowState.Failed => "CriticalTintBrush",
        _ => null,
    };

    public bool ProgressVisibility =>
        IsSelected && State is GuideRowState.Downloading or GuideRowState.NeedsNewerAddon;

    public bool MessageVisibility =>
        IsSelected && State is GuideRowState.Failed or GuideRowState.NeedsNewerAddon or GuideRowState.Unfinished or GuideRowState.ChangedOnDisk;

    public string MessageText => State switch
    {
        GuideRowState.Failed => FailureText ?? "Download failed. Retrying in 10 s.",
        GuideRowState.NeedsNewerAddon => $"Fetching a build for RXPGuides {_card.AddonVersion}",
        GuideRowState.Unfinished => "Import did not finish; it runs again on the next login",
        GuideRowState.ChangedOnDisk => "Edited outside Steward. Use Write again to restore it.",
        _ => string.Empty,
    };

    public string MessageBrush => State == GuideRowState.Failed ? "SystemFillColorCriticalBrush" : "TextFillColorSecondaryBrush";

    public bool RetryVisibility => IsSelected && State == GuideRowState.Failed;

    public bool UpdatedVisibility => !MessageVisibility;

    [RelayCommand]
    private Task RetryAsync() => _card.ResyncAsync();

    [RelayCommand]
    private Task ForceInstallAsync() => _card.SetForcedAsync(ProductName, true);

    [RelayCommand]
    private Task StopForcingAsync() => _card.SetForcedAsync(ProductName, false);

    partial void OnIsSelectedChanged(bool value)
    {
        NotifyDerived();
        if (!value)
        {
            State = GuideRowState.None;
        }

        _card.SelectionChanged();
    }

    partial void OnStateChanged(GuideRowState value) => NotifyDerived();

    private void NotifyDerived()
    {
        foreach (var name in DerivedNames)
        {
            OnPropertyChanged(name);
        }
    }
}

public sealed partial class RestedXpInstallViewModel : ObservableObject
{
    private readonly Func<RestedXpInstallViewModel, Task> _choiceChanged;
    private readonly Func<RestedXpInstallViewModel, string, bool, Task>? _forcedChanged;
    private readonly IUiPlatform _platform;
    private bool _isLoading;

    public RestedXpInstallViewModel(
        WowInstall install,
        Func<RestedXpInstallViewModel, Task> choiceChanged,
        IUiPlatform platform,
        Func<RestedXpInstallViewModel, string, bool, Task>? forcedChanged = null)
    {
        Install = install;
        DisplayName = install.DisplayName;
        _choiceChanged = choiceChanged;
        _forcedChanged = forcedChanged;
        _platform = platform;
    }

    public Task SetForcedAsync(string productName, bool forced) => _forcedChanged?.Invoke(this, productName, forced) ?? Task.CompletedTask;

    public WowInstall Install { get; }

    [ObservableProperty]
    public partial string DisplayName { get; set; }

    public string FlavourPath => Install.FlavourPath;

    public ObservableCollection<GuideRowViewModel> Rows { get; } = [];

    public IReadOnlyList<GuideRowViewModel> SelectedRows => [.. Rows.Where(row => row.IsSelected)];

    public IReadOnlyList<string> SelectedProducts => [.. SelectedRows.Select(row => row.ProductName)];

    [ObservableProperty]
    public partial string? AddonVersion { get; set; }

    [ObservableProperty]
    public partial object? AddonIcon { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BaseGuidesText))]
    public partial DateTimeOffset? AddonReleasedAt { get; set; }

    public string BaseGuidesText => AddonReleasedAt is { } at
        ? $"Included with the addon, updated {RelativeTime.Describe(at, DateTimeOffset.Now)}"
        : "Included with the addon";

    [ObservableProperty]
    public partial bool IsSessionActive { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoGuidesVisibility))]
    public partial bool IsCatalogueLoaded { get; set; }

    [ObservableProperty]
    public partial bool LoadingVisibility { get; set; }

    public bool NoGuidesVisibility => IsCatalogueLoaded && Rows.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WrittenText))]
    public partial DateTimeOffset? WrittenAt { get; set; }

    public string GuidesFilePath => Path.Combine(Install.AddOnsPath, StewardGuidesAddon.FolderName, "Guides.lua");

    public string WrittenText => WrittenAt is { } at ? $" · written {SyncViewModel.Relative(at)}" : " · not written yet";

    public bool ReloadNoticeVisibility(WowClientProcess? client, DateTimeOffset? writtenAt) =>
        SavedVariablesFreshness.AwaitsReload(Install.FlavourPath, writtenAt, client);

    public void RefreshRelativeTimes()
    {
        OnPropertyChanged(nameof(WrittenText));
        OnPropertyChanged(nameof(WrittenAt));
        OnPropertyChanged(nameof(BaseGuidesText));
    }

    public void SetProducts(
        IReadOnlyList<string> products,
        IReadOnlyCollection<string> selected,
        IReadOnlyDictionary<string, long> timestamps,
        IReadOnlyDictionary<string, Uri> images,
        Func<string, bool> isAllowed,
        Func<string, bool>? isForced = null)
    {
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(timestamps);
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(isAllowed);

        _isLoading = true;
        for (var i = 0; i < products.Count; i++)
        {
            var product = products[i];
            var updatedAt = timestamps.TryGetValue(product, out var timestamp)
                ? DateTimeOffset.FromUnixTimeMilliseconds(timestamp)
                : (DateTimeOffset?)null;
            var allowed = isAllowed(product);
            var forced = isForced?.Invoke(product) ?? false;
            var image = images.GetValueOrDefault(product);
            var isSelected = allowed && selected.Contains(product, StringComparer.Ordinal);
            if (i < Rows.Count && Rows[i].Matches(product, image, updatedAt, allowed, forced))
            {
                Rows[i].IsSelected = isSelected;
                continue;
            }

            var row = new GuideRowViewModel(this, product, image, updatedAt, allowed, _platform, forced) { IsSelected = isSelected };
            if (i < Rows.Count)
            {
                Rows[i] = row;
            }
            else
            {
                Rows.Add(row);
            }
        }

        while (Rows.Count > products.Count)
        {
            Rows.RemoveAt(Rows.Count - 1);
        }

        _isLoading = false;
        OnPropertyChanged(nameof(NoGuidesVisibility));
    }

    public void SelectionChanged()
    {
        if (!_isLoading)
        {
            _ = _choiceChanged(this);
        }
    }

    public Task ResyncAsync() => _choiceChanged(this);
}

public sealed partial class RestedXpViewModel : ObservableObject, IDisposable
{
    public const string AddonId = "restedxp";

    private static readonly TimeSpan DownloadingDelay = TimeSpan.FromMilliseconds(300);

    // RestedXP's Keycloak ends every session 10 hours after sign-in and a refresh cannot extend it.
    private static readonly TimeSpan RenewAfter = TimeSpan.FromHours(9.5);

    private readonly RestedXpService _service;
    private readonly Func<bool> _hasGuidesFeature;
    private readonly IUiPlatform _platform;
    private readonly Dictionary<string, SavedVariablesWatcher> _watchers = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan PendingSignInLifetime = TimeSpan.FromMinutes(10);

    private bool _catalogueFailed;
    private bool _autoSignInTried;
    private RestedXpPendingSignIn? _pendingSignIn;
    private DateTimeOffset _pendingSince;

    public RestedXpViewModel(RestedXpService service, Func<bool> hasGuidesFeature, IUiPlatform platform)
    {
        _service = service;
        _hasGuidesFeature = hasGuidesFeature;
        _platform = platform;
        IsSignedIn = service.TryRestore();
        SignedInAs = service.Username;
        BattleTag = service.BattleTag;
        HasSignedInBefore = service.HasSignedInBefore;
        IsSessionExpired = HasSignedInBefore && !IsSignedIn;
        HasSavedCredentials = service.SavedCredentials is not null;
    }

    public const string RememberLabel = "Remember my RestedXP username and password on this device";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RememberHintVisibility), nameof(SessionExpiredMessage))]
    public partial bool HasSavedCredentials { get; set; }

    public bool RememberHintVisibility => (IsSignedIn || HasSignedInBefore) && !HasSavedCredentials && !SessionBannerVisibility;

    public static string RememberHint => $"RestedXP now signs you out 10 hours after each sign-in. Turn on \"{RememberLabel}\" so Steward can sign you in again by itself.";

    public const string SignInWaitingText = "RestedXP needs you to finish signing in";

    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

    public Action? NotifySignInWaiting { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SessionBannerVisibility), nameof(SessionExpiredMessage), nameof(RememberHintVisibility))]
    public partial bool IsSignInWaiting { get; set; }

    public bool SessionBannerVisibility => IsSessionExpired || IsSignInWaiting;

    public string SessionExpiredMessage => IsSignInWaiting
        ? $"{SignInWaitingText}. The sign-in is waiting at the step that needs you."
        : HasSavedCredentials
        ? "Your RestedXP session expired. Sign in again to keep your guides current."
        : $"Your RestedXP session expired. Sign in again, and turn on \"{RememberLabel}\" so Steward can sign you in again by itself.";

    private void RememberCredentials(RestedXpCredentials? credentials)
    {
        _service.RememberCredentials(credentials);
        HasSavedCredentials = _service.SavedCredentials is not null;
    }

    public ObservableCollection<RestedXpInstallViewModel> Guides { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RememberHintVisibility))]
    public partial bool IsSignedIn { get; set; }

    [ObservableProperty]
    public partial string? SignedInAs { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubtitleDetails))]
    public partial string? BattleTag { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SubtitleDetails))]
    public partial DateTimeOffset? LastCheckedAt { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RememberHintVisibility), nameof(SessionBannerVisibility))]
    public partial bool IsSessionExpired { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RememberHintVisibility))]
    public partial bool HasSignedInBefore { get; set; }

    public Func<RestedXpCredentials?, bool, Task<RestedXpSignInResult>>? ShowWebSignIn { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorVisibility))]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(BusyVisibility))]
    public partial bool IsBusy { get; set; }

    public bool IsPreview { get; private set; }

    public static bool IsCatalogueLoading(bool signedIn, bool hasCatalogue, bool fetchFailed) =>
        signedIn && !hasCatalogue && !fetchFailed;

    public string SubtitleDetails => string.Concat(
        string.IsNullOrEmpty(BattleTag) ? "" : $" · {BattleTag}",
        LastCheckedAt is { } at ? $" · checked {SyncViewModel.Relative(at)}" : "");

    public void RefreshRelativeTimes()
    {
        OnPropertyChanged(nameof(SubtitleDetails));
        foreach (var card in Guides)
        {
            card.RefreshRelativeTimes();
        }
    }

    public bool ErrorVisibility => !string.IsNullOrEmpty(ErrorMessage);

    public bool BusyVisibility => IsBusy;

    public bool IsIdle => !IsBusy;

    public void ApplyPreview(string email, string battleTag, RestedXpInstallViewModel card, bool signedIn, bool expired)
    {
        IsPreview = true;
        Guides.Clear();
        if (card is not null)
        {
            Guides.Add(card);
        }

        SignedInAs = email;
        BattleTag = battleTag;
        IsSignedIn = signedIn;
        IsSessionExpired = expired;
    }

    public void SetInstalls(IEnumerable<WowInstallViewModel> installs)
    {
        ArgumentNullException.ThrowIfNull(installs);

        if (IsPreview)
        {
            return;
        }

        var wanted = installs.ToList();
        foreach (var gone in Guides.Where(g => !wanted.Any(i => string.Equals(i.FlavourPath, g.FlavourPath, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            Guides.Remove(gone);
        }

        foreach (var install in wanted)
        {
            var card = Guides.FirstOrDefault(g => string.Equals(g.FlavourPath, install.FlavourPath, StringComparison.OrdinalIgnoreCase));
            if (card is null)
            {
                card = new RestedXpInstallViewModel(install.Install, OnChoiceChangedAsync, _platform, OnForcedChangedAsync);
                LoadProducts(card);
                Guides.Add(card);
            }

            card.DisplayName = install.Label;
            card.IsSessionActive = IsSignedIn;
            var addon = install.AddonRows.FirstOrDefault(row => string.Equals(row.AddonId, AddonId, StringComparison.OrdinalIgnoreCase));
            card.AddonVersion = addon?.InstalledVersion;
            card.AddonIcon = addon?.Icon;
            card.AddonReleasedAt = addon?.ReleasedAt;
        }

        SyncWatchers();
    }

    public void Dispose()
    {
        foreach (var watcher in _watchers.Values)
        {
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    private void SyncWatchers()
    {
        if (!_hasGuidesFeature())
        {
            foreach (var watcher in _watchers.Values)
            {
                watcher.Dispose();
            }

            _watchers.Clear();
            return;
        }

        foreach (var gone in _watchers.Keys.Where(path => !Guides.Any(g => string.Equals(g.FlavourPath, path, StringComparison.OrdinalIgnoreCase))).ToList())
        {
            _watchers[gone].Dispose();
            _watchers.Remove(gone);
        }

        foreach (var card in Guides.Where(g => !_watchers.ContainsKey(g.FlavourPath)))
        {
            var flavourPath = card.FlavourPath;
            var watcher = SavedVariablesWatcher.TryCreate(
                flavourPath,
                StewardGuidesSavedVariables.FileName,
                () => _platform.TryEnqueue(() => Confirm(flavourPath)));
            if (watcher is not null)
            {
                _watchers[flavourPath] = watcher;
            }
        }
    }

    public async Task RefreshSessionAsync()
    {
        if (IsPreview || !_hasGuidesFeature())
        {
            return;
        }

        ExpirePendingSignIn();
        if (!_service.IsSignedIn)
        {
            if (HasSignedInBefore)
            {
                await TryAutoSignInAsync().ConfigureAwait(true);
            }

            return;
        }

        if (IsRenewalDue(_service.SignedInAt, Clock()))
        {
            await TryAutoSignInAsync(renew: true).ConfigureAwait(true);
            return;
        }

        try
        {
            await _service.AcquireAccessTokenAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (RestedXpSessionExpiredException)
        {
            DropSession();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task CheckAsync()
    {
        if (IsPreview || !_service.IsSignedIn || !_hasGuidesFeature())
        {
            return;
        }

        SetCatalogueFailed(false);
        try
        {
            await _service.LoadCatalogueAsync(CancellationToken.None).ConfigureAwait(true);
            LastCheckedAt = DateTimeOffset.Now;
        }
        catch (RestedXpSessionExpiredException)
        {
            DropSession();
            return;
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            ErrorMessage = ex.Message;
            SetCatalogueFailed(true);
            return;
        }

        foreach (var card in Guides.ToList())
        {
            LoadProducts(card);
            await SyncAsync(card).ConfigureAwait(true);
        }

        BattleTag = _service.BattleTag;
    }

    private void LoadProducts(RestedXpInstallViewModel card)
    {
        card.SetProducts(
            _service.Products,
            [.. _service.GuideChoices(card.Install)],
            _service.Timestamps,
            _service.ProductImages,
            product => _service.IsAllowed(card.Install, product),
            product => _service.IsForced(card.Install, product));
        card.WrittenAt = _service.WrittenAt(card.Install);
        ApplyCatalogueState(card);
    }

    private void ApplyCatalogueState(RestedXpInstallViewModel card)
    {
        card.IsCatalogueLoaded = _service.HasCatalogue;
        card.LoadingVisibility = IsCatalogueLoading(IsSignedIn, _service.HasCatalogue, _catalogueFailed);
    }

    private void SetCatalogueFailed(bool failed)
    {
        _catalogueFailed = failed;
        foreach (var card in Guides)
        {
            ApplyCatalogueState(card);
        }
    }

    partial void OnIsSignedInChanged(bool value)
    {
        if (!IsPreview)
        {
            SetCatalogueFailed(false);
        }
    }

    [RelayCommand]
    private async Task SignInAsync()
    {
        if (ShowWebSignIn is not { } showWebSignIn)
        {
            return;
        }

        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var pending = TakePendingSignIn();
            var result = pending is null
                ? await showWebSignIn(_service.SavedCredentials, false).ConfigureAwait(true)
                : await pending.RevealAsync().ConfigureAwait(true);
            if (IsPreview)
            {
                return;
            }

            if (result.Outcome is RestedXpSignInOutcome.Rejected && _service.SavedCredentials is { } saved)
            {
                RememberCredentials(saved with { Failed = true });
            }
            else if (!result.Remember)
            {
                RememberCredentials(null);
            }

            if (result is not { Outcome: RestedXpSignInOutcome.SignedIn, Harvest: { } harvest })
            {
                return;
            }

            await CompleteSignInAsync(harvest).ConfigureAwait(true);
            if (result is { Remember: true, Typed: { } typed })
            {
                RememberCredentials(typed with { Failed = false });
            }
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void ApplyWaitingPreview(RestedXpPendingSignIn pending)
    {
        _pendingSignIn = pending;
        _pendingSince = Clock();
        IsSignInWaiting = true;
    }

    private RestedXpPendingSignIn? TakePendingSignIn()
    {
        var pending = _pendingSignIn;
        _pendingSignIn = null;
        IsSignInWaiting = false;
        return pending;
    }

    private void ExpirePendingSignIn()
    {
        if (_pendingSignIn is not null && Clock() - _pendingSince >= PendingSignInLifetime)
        {
            TakePendingSignIn()!.Close();
        }
    }

    public static bool IsRenewalDue(DateTimeOffset? signedInAt, DateTimeOffset now) =>
        signedInAt is { } at && now - at >= RenewAfter;

    private async Task TryAutoSignInAsync(bool renew = false)
    {
        if (_autoSignInTried || IsPreview || (IsSignedIn && !renew) || ShowWebSignIn is not { } showWebSignIn || !_hasGuidesFeature()
            || _service.SavedCredentials is not { Failed: false } saved)
        {
            return;
        }

        _autoSignInTried = true;
        try
        {
            var result = await showWebSignIn(saved, true).ConfigureAwait(true);
            if (result.Pending is { } pending)
            {
                _pendingSignIn = pending;
                _pendingSince = Clock();
                IsSignInWaiting = true;
                NotifySignInWaiting?.Invoke();
            }
            else if (result.Outcome is RestedXpSignInOutcome.Rejected)
            {
                RememberCredentials(saved with { Failed = true });
            }
            else if (result is { Outcome: RestedXpSignInOutcome.SignedIn, Harvest: { } harvest })
            {
                await CompleteSignInAsync(harvest).ConfigureAwait(true);
            }
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            ErrorMessage = ex.Message;
        }
    }

    private async Task CompleteSignInAsync(RestedXpHarvest harvest)
    {
        await _service
            .CompleteSignInAsync(harvest.Token, harvest.RefreshToken, harvest.ExpiresAt, harvest.Username, CancellationToken.None)
            .ConfigureAwait(true);
        _autoSignInTried = false;
        await AfterSignInAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void SignOut()
    {
        TakePendingSignIn()?.Close();
        _service.SignOut();
        HasSignedInBefore = false;
        HasSavedCredentials = false;
        IsSignedIn = false;
        SignedInAs = null;
        BattleTag = null;
        LastCheckedAt = null;
        IsSessionExpired = false;
        ErrorMessage = null;
        foreach (var card in Guides)
        {
            card.SetProducts([], [], _service.Timestamps, _service.ProductImages, _ => false);
            card.IsSessionActive = false;
        }
    }

    private async Task AfterSignInAsync()
    {
        IsSignedIn = _service.IsSignedIn;
        HasSignedInBefore = _service.HasSignedInBefore;
        IsSessionExpired = false;
        SignedInAs = _service.Username;
        foreach (var card in Guides)
        {
            card.IsSessionActive = true;
        }

        await CheckAsync().ConfigureAwait(true);
    }

    private void DropSession()
    {
        IsSignedIn = false;
        IsSessionExpired = true;
        foreach (var card in Guides)
        {
            card.IsSessionActive = false;
        }

        _ = TryAutoSignInAsync();
    }

    private async Task OnChoiceChangedAsync(RestedXpInstallViewModel card)
    {
        _service.SetGuideChoices(card.FlavourPath, card.SelectedProducts);
        await SyncAsync(card).ConfigureAwait(true);
    }

    private async Task OnForcedChangedAsync(RestedXpInstallViewModel card, string product, bool forced)
    {
        var selected = card.SelectedProducts.Where(selectedProduct => selectedProduct != product).ToList();
        if (forced)
        {
            selected.Add(product);
        }

        _service.SetForced(card.FlavourPath, product, forced);
        _service.SetGuideChoices(card.FlavourPath, selected);
        LoadProducts(card);
        await SyncAsync(card).ConfigureAwait(true);
    }

    public async Task RewriteAfterInstallAsync(WowInstall install)
    {
        var card = Guides.FirstOrDefault(card => string.Equals(card.FlavourPath, install.FlavourPath, StringComparison.OrdinalIgnoreCase));
        if (card is not null && IsSignedIn && card.SelectedProducts.Count > 0)
        {
            await SyncAsync(card).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task WriteAgainAsync()
    {
        foreach (var card in Guides.Where(card => card.SelectedProducts.Count > 0))
        {
            await SyncAsync(card, force: true).ConfigureAwait(true);
        }
    }

    private async Task SyncAsync(RestedXpInstallViewModel card, bool force = false)
    {
        if (IsPreview)
        {
            return;
        }

        var rows = card.SelectedRows;
        try
        {
            var sync = _service.SyncAsync(card.Install, card.SelectedProducts, CancellationToken.None, force);
            await ((Task)sync).WaitAsync(DownloadingDelay).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
            if (!sync.IsCompleted)
            {
                foreach (var row in rows)
                {
                    row.State = GuideRowState.Downloading;
                }
            }

            var results = await sync.ConfigureAwait(true);
            foreach (var row in rows)
            {
                row.FailureText = null;
                row.State = results.TryGetValue(row.ProductName, out var result) ? Map(result) : GuideRowState.None;
            }

            card.WrittenAt = _service.WrittenAt(card.Install);
            Confirm(card);
        }
        catch (RestedXpSessionExpiredException)
        {
            DropSession();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            ErrorMessage = ex.Message;
            foreach (var row in rows)
            {
                row.State = GuideRowState.Failed;
            }
        }
    }

    public void Confirm(string flavourPath)
    {
        var card = Guides.FirstOrDefault(g => string.Equals(g.FlavourPath, flavourPath, StringComparison.OrdinalIgnoreCase));
        if (card is not null)
        {
            Confirm(card);
        }
    }

    private void Confirm(RestedXpInstallViewModel card)
    {
        if (IsPreview || !_hasGuidesFeature())
        {
            return;
        }

        var results = _service.Confirm(card.Install, card.SelectedProducts);
        foreach (var row in card.SelectedRows.Where(row => row.State is GuideRowState.InGame or GuideRowState.Written))
        {
            if (results.TryGetValue(row.ProductName, out var result))
            {
                row.FailureText = result.Outcome is GuideSyncOutcome.Rejected ? result.Error : null;
                row.State = Map(result);
            }
        }
    }

    private static bool IsRecoverable(Exception exception) =>
        exception is HttpRequestException or JsonException or NotSupportedException or OperationCanceledException or SessionExpiredException;

    private static GuideRowState Map(GuideSyncResult result) => result switch
    {
        { Outcome: GuideSyncOutcome.Unfinished } => GuideRowState.Unfinished,
        { Outcome: GuideSyncOutcome.ChangedOnDisk } => GuideRowState.ChangedOnDisk,
        { Error: not null } => GuideRowState.Failed,
        { Outcome: GuideSyncOutcome.NotInstalled } => GuideRowState.None,
        { Outcome: GuideSyncOutcome.UpToDate } => GuideRowState.InGame,
        { Outcome: GuideSyncOutcome.Written } => GuideRowState.Written,
        { Outcome: GuideSyncOutcome.NeedsNewerAddon } => GuideRowState.NeedsNewerAddon,
        _ => GuideRowState.Downloading,
    };
}
