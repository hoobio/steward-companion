using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Steward.App.Services;
using Steward.Core;
using Steward.Core.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Steward.App.ViewModels;

public sealed partial class LocalAddonRowViewModel : ObservableObject, IAddonTableRow
{
    private readonly WowInstall _install;
    private readonly LocalAddon _addon;
    private readonly AppStateStore _stateStore;
    private readonly Func<string, string, Task<bool>> _confirmUninstall;
    private readonly Action<LocalAddonRowViewModel> _removed;
    private readonly Action<LocalAddonRowViewModel> _adopt;
    private readonly IUiPlatform _platform;
    private readonly ILogger _logger;

    public LocalAddonRowViewModel(
        WowInstall install,
        LocalAddon addon,
        AppStateStore stateStore,
        string? outOfDateTip,
        Func<string, string, Task<bool>> confirmUninstall,
        Action<LocalAddonRowViewModel> removed,
        IReadOnlyList<ProviderAddonRecord> matches,
        bool isKeptLocal,
        Action<LocalAddonRowViewModel> adopt,
        IUiPlatform platform,
        ILogger logger)
    {
        _platform = platform;
        _logger = logger;
        _install = install;
        _addon = addon;
        _stateStore = stateStore;
        _confirmUninstall = confirmUninstall;
        _removed = removed;
        _adopt = adopt;
        Matches = matches;
        IsKeptLocal = isKeptLocal;
        OutOfDateTip = outOfDateTip;
        InitialsColor = InitialsTile.Color(addon.FolderName);
        LoadIconAsync().LogFailures(logger, $"Icon load for {addon.FolderName}");
        LoadLastUpdatedAsync().LogFailures(logger, $"Last updated lookup for {addon.FolderName}");
    }

    [ObservableProperty]
    public partial DateTimeOffset? LastUpdated { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVersionTip))]
    public partial string? VersionTip { get; private set; }

    public bool HasVersionTip => VersionTip is not null;

    public bool IsCompact { get; set; }

    [ObservableProperty]
    public partial SearchMatch? NameMatch { get; set; }

    public int StatusRank => (int)(IsHidden ? AddonRowStatus.Hidden : AddonRowStatus.Local);

    public bool StatusDashVisibility => !IsHidden && !CanAdopt;

    public IReadOnlyList<ProviderAddonRecord> Matches { get; }

    public ProviderAddonRecord? Match => Matches.Count > 0 ? Matches[0] : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdopt), nameof(AdoptVisibility), nameof(AdoptFromMenuVisibility), nameof(StatusDashVisibility))]
    public partial bool IsKeptLocal { get; set; }

    public bool CanAdopt => Match is not null && !IsKeptLocal;

    public bool AdoptVisibility => CanAdopt && !IsHidden;

    public bool AdoptFromMenuVisibility => Match is not null && IsKeptLocal;

    public string AdoptAccessibleName => $"Adopt {DisplayName} from {Match?.Source ?? CurseForgeAddons.Source}";

    public string AdoptMenuHeader => $"Adopt from {Match?.Source ?? CurseForgeAddons.Source}";

    private async Task LoadLastUpdatedAsync()
    {
        LastUpdated = await Task.Run(() => TocTime.LastWrite(_install.AddOnsPath, _addon.FolderName)).ConfigureAwait(true);
        VersionTip = TocTime.Describe("Installed", LastUpdated);
    }

    public uint InitialsColor { get; }

    [ObservableProperty]
    public partial object? Icon { get; set; }

    private async Task LoadIconAsync() =>
        Icon = Uri.TryCreate(Match?.IconUrl, UriKind.Absolute, out var icon)
            ? _platform.ImageFromUri(icon, 30)
            : await LocalAddonIcon.LoadAsync(_platform, _install.AddOnsPath, _addon.FolderName, _logger).ConfigureAwait(true);

    public string DisplayName => Match?.Name ?? _addon.Name;

    public string Source => "Local";

    public string HiddenId => _addon.FolderName;

    public bool IsPendingUpdate => false;

    public string Initials => InitialsTile.Text(DisplayName);

    public string FolderName => _addon.FolderName;

    public IReadOnlyList<FolderEntry> ExtraFolders => [.. _addon.FoldedFolders.Select(folder => new FolderEntry(_install.AddOnsPath, folder, TocFile.InterfaceNumber(_install.ClientVersion)))];

    public string ExtraFoldersText => FolderEntry.Summary(_addon.FoldedFolders.Count);

    public bool ExtraFoldersVisibility => _addon.FoldedFolders.Count > 0;

    public string Version => IsRemoving ? "Uninstalling" : _addon.Version ?? "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Version))]
    public partial bool IsRemoving { get; private set; }

    public string? OutOfDateTip { get; }

    public bool OutOfDateVisibility => OutOfDateTip is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HideLabel), nameof(HiddenPillVisibility), nameof(StatusDashVisibility), nameof(StatusRank), nameof(AdoptVisibility))]
    public partial bool IsHidden { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FailedVisibility))]
    public partial string? FailureMessage { get; set; }

    public string HideLabel => IsHidden ? "Show addon" : "Hide addon";

    public bool HiddenPillVisibility => IsHidden;

    public bool FailedVisibility => FailureMessage is not null;

    private string FolderPath => Path.Combine(_install.AddOnsPath, _addon.FolderName);

    public bool IsSameRow(LocalAddon addon, IReadOnlyList<ProviderAddonRecord> matches) =>
        matches.Select(match => match.Id).SequenceEqual(Matches.Select(match => match.Id))
        && string.Equals(addon.FolderName, _addon.FolderName, StringComparison.OrdinalIgnoreCase)
        && addon.Name == _addon.Name
        && addon.Version == _addon.Version
        && addon.Interface == _addon.Interface
        && addon.FoldedFolders.SequenceEqual(_addon.FoldedFolders, StringComparer.OrdinalIgnoreCase);

    [RelayCommand]
    private void ToggleHidden()
    {
        _stateStore.Update(state =>
        {
            if (IsHidden)
            {
                state.HiddenAddons.RemoveAll(id => string.Equals(id, HiddenId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                state.HiddenAddons.Add(HiddenId);
            }

            return state;
        });
        IsHidden = !IsHidden;
    }

    [RelayCommand]
    private void Adopt() => _adopt(this);

    [RelayCommand]
    private void OpenFolder() =>
        ShellOpen.Open(Directory.Exists(FolderPath) ? FolderPath : _install.AddOnsPath);

    [RelayCommand]
    private async Task UninstallAsync()
    {
        var folders = _addon.FoldedFolders.Count == 0
            ? _addon.FolderName
            : $"{_addon.FolderName} and {_addon.FoldedFolders.Count} more folder{(_addon.FoldedFolders.Count == 1 ? "" : "s")}";
        if (!await _confirmUninstall(DisplayName, folders).ConfigureAwait(true))
        {
            return;
        }

        var all = _addon.FoldedFolders.Prepend(_addon.FolderName).ToList();
        if (all.Select(folder => AddonUpdater.RemovalRefusal(_install.AddOnsPath, folder)).FirstOrDefault(message => message is not null) is { } refusal)
        {
            FailureMessage = $"Uninstall failed, nothing was deleted: {refusal}";
            return;
        }

        IsRemoving = true;
        FailureMessage = null;
        try
        {
            var outcome = await AddonRecycler.RecycleFoldersAsync(_install.AddOnsPath, all).ConfigureAwait(true);
            FailureMessage = outcome.Failure;
            LeftFolders = outcome.Left;
            if (outcome.Moved.Count > 0)
            {
                _removed(this);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, $"Uninstall of {_addon.FolderName} from {_install.AddOnsPath} failed");
            FailureMessage = $"Uninstall failed: {ex.Message}";
        }
        finally
        {
            IsRemoving = false;
        }
    }

    internal IReadOnlyList<string> LeftFolders { get; private set; } = [];

    internal bool HasFolder(string folder) =>
        string.Equals(_addon.FolderName, folder, StringComparison.OrdinalIgnoreCase) || _addon.FoldedFolders.Contains(folder, StringComparer.OrdinalIgnoreCase);
}
