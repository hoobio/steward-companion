using CommunityToolkit.Mvvm.ComponentModel;

using Steward.App.Services;
using Steward.Core;
using Steward.Core.Diagnostics;

namespace Steward.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly HashSet<int> _lostAccessWaits = [];
    private readonly SemaphoreSlim _lostAccessGate = new(1, 1);
    private readonly SessionRevocation _revocation = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AccessRemovedVisibility))]
    public partial string? AccessRemovedNotice { get; set; }

    public bool AccessRemovedVisibility => AccessRemovedNotice is not null;

    partial void OnIsSignedInChanged(bool value) => _revocation.SetSignedIn(value);

    public void ReportSessionRevoked()
    {
        if (!_revocation.Report())
        {
            return;
        }

        RunOnUi(() =>
        {
            if (IsSignedIn)
            {
                SignOutTo(GateFailure.SessionExpired);
            }
        });
    }

    private void QueueRevokedRemovals()
    {
        if (!_revocation.Take())
        {
            return;
        }

        _stateStore.Update(state =>
        {
            var lost = AccessLoss.Revoke(state, _addonCatalogue, DateTimeOffset.Now);
            _logger.Info($"Session revoked: {lost.Values.Count(entry => entry.Due)} Steward addon install(s) queued for removal");
            return state with { LostAccess = lost };
        });
    }

    private void TrackLostAccess(IReadOnlyList<ManagedAddon>? previous, IReadOnlyList<CatalogueAddon>? current)
    {
        var state = _stateStore.Load();
        var lost = AccessLoss.Track(state, previous, current, DateTimeOffset.Now);
        if (lost.Count != state.LostAccess.Count || lost.Any(entry => !state.LostAccess.TryGetValue(entry.Key, out var old) || old.Due != entry.Value.Due))
        {
            _stateStore.Update(current => current with { LostAccess = lost });
        }

        RemoveLostAccessAddons();
    }

    private void RemoveLostAccessAddons() => RemoveLostAccessAddonsAsync().LogFailures(_logger, "Removing addons after access ended");

    private async Task RemoveLostAccessAddonsAsync()
    {
        await _lostAccessGate.WaitAsync().ConfigureAwait(true);
        try
        {
            await RemoveDueAddonsAsync().ConfigureAwait(true);
        }
        finally
        {
            _lostAccessGate.Release();
        }
    }

    private async Task RemoveDueAddonsAsync()
    {
        var state = _stateStore.Load();
        if (!state.LostAccess.Values.Any(entry => entry.Due))
        {
            return;
        }

        var busy = Installs.SelectMany(install => install.AddonRows).Where(row => row.IsBusy).Select(row => row.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var before = state.LostAccess.Keys.ToList();
        var running = new List<WowClientProcess>();
        var removed = await Task.Run(() =>
        {
            var clients = WowClient.Snapshot();
            return AccessLoss.RemoveDue(
                state,
                entry =>
                {
                    if (WowClient.Find(entry.FlavourPath, clients) is { } client)
                    {
                        running.Add(client);
                        return true;
                    }

                    return busy.Contains(AppStateStore.Key(entry.FlavourPath, entry.Id));
                },
                (entry, ex) => _logger.Warn(ex, $"Could not remove {entry.Id} from {entry.FlavourPath} after access ended"));
        }).ConfigureAwait(true);
        var settled = before.Where(key => !state.LostAccess.ContainsKey(key)).ToList();
        _stateStore.Update(current =>
        {
            foreach (var key in settled)
            {
                current.LostAccess.Remove(key);
            }

            foreach (var key in removed.Select(entry => AppStateStore.Key(entry.FlavourPath, entry.Id)))
            {
                current.Installs.Remove(key);
                current.IgnoredAddons.RemoveAll(ignored => string.Equals(ignored, key, StringComparison.OrdinalIgnoreCase));
                AddonGroups.Withdraw(current, key);
            }

            return current;
        });

        foreach (var entry in removed)
        {
            _logger.Info($"Removed {entry.Id} ({string.Join(", ", entry.Folders)}) from {entry.FlavourPath}: access ended");
        }

        foreach (var notice in AccessLoss.Notices(removed, state.RetiredAddons, IsSignedIn ? null : AccessRemovedNotice))
        {
            if (IsSignedIn)
            {
                ShowLocalInfoBanner(notice);
            }
            else
            {
                AccessRemovedNotice = AccessRemovedNotice is { } earlier ? $"{earlier}\n{notice}" : notice;
            }
        }

        foreach (var install in Installs.Where(install => removed.Any(entry => string.Equals(entry.FlavourPath, install.FlavourPath, StringComparison.OrdinalIgnoreCase))))
        {
            _ = install.RescanLocalAsync();
        }

        foreach (var client in running.Distinct())
        {
            if (_lostAccessWaits.Add(client.ProcessId))
            {
                RemoveAfterExitAsync(client.ProcessId).LogFailures(_logger, "Removing addons after the game closed");
            }
        }
    }

    private async Task RemoveAfterExitAsync(int processId)
    {
        try
        {
            await WowClient.WaitForExitAsync(processId, CancellationToken.None).ConfigureAwait(true);
        }
        finally
        {
            _lostAccessWaits.Remove(processId);
        }

        await RemoveLostAccessAddonsAsync().ConfigureAwait(true);
    }
}
