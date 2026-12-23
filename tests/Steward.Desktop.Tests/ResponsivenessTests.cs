using System.Net;
using System.Reflection;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Steward.App.Services;
using Steward.App.ViewModels;
using Steward.Core;
using Steward.Desktop.Services;
using Steward.Desktop.Tests.UiPaths;

namespace Steward.Desktop.Tests;

public sealed class ResponsivenessTests(AvaloniaSession session)
{
    private static readonly ManagedAddon Base = new("base", "Base", "https://example.test/base/", false, "Base", null, AddonCatalogue.StewardSource);

    private static readonly ManagedAddon Extra = new("extra", "Extra", "https://example.test/extra/", false, "Extra", null, AddonCatalogue.StewardSource)
    {
        Requires = [new AddonRequirement("base")],
    };

    public static TheoryData<Exception, bool> Failures => new()
    {
        { new IOException("in use"), true },
        { new UnauthorizedAccessException("in use"), true },
        { new TaskCanceledException("timed out"), true },
        { new HttpRequestException("slow down", null, HttpStatusCode.TooManyRequests), true },
        { new HttpRequestException("bad gateway", null, HttpStatusCode.BadGateway), true },
        { new InvalidDataException("not a zip"), false },
    };

    [Theory]
    [MemberData(nameof(Failures), DisableDiscoveryEnumeration = true)]
    public void Only_a_failure_that_can_clear_by_itself_is_retried(Exception failure, bool retried) =>
        Assert.Equal(retried, AddonRowViewModel.IsTransient(failure));

    [Fact]
    public void A_failed_update_is_offered_to_the_next_automatic_pass_once_then_backs_off() => session.Run(() =>
    {
        using var host = session.NewHost();
        using var install = NewInstall(host.Services, (_, _) => Task.FromResult(false));
        var row = install.AddonRows.Single(row => row.AddonId == "base");
        Assert.True(row.CanAutoApply);

        Complete(row.UpdateCommand.ExecuteAsync(null));
        Assert.Equal((AddonRowState.Failed, true), (row.State, row.CanAutoApply));

        Complete(row.UpdateCommand.ExecuteAsync(null));
        Assert.Equal((AddonRowState.Failed, false), (row.State, row.CanAutoApply));
    });

    [Fact]
    public void An_uninstall_waits_for_a_dependant_that_is_updating_and_says_so() => session.Run(() =>
    {
        using var host = session.NewHost();
        using var install = NewInstall(host.Services, (_, _) => Task.FromResult(true));
        var row = install.AddonRows.Single(row => row.AddonId == "base");
        var dependant = install.AddonRows.Single(row => row.AddonId == "extra");
        dependant.IsBusy = true;

        var uninstall = row.UninstallCommand.ExecuteAsync(null);
        AvaloniaSession.WaitFor(() => row.StatusMessage is not null);
        Assert.Equal("Uninstalling once Extra finishes updating.", row.StatusMessage);
        Assert.False(row.UninstallCommand.CanExecute(null));
        Assert.True(Directory.Exists(Path.Combine(install.AddOnsPath, "Base")));

        var wasRemoving = false;
        row.PropertyChanged += (_, _) => wasRemoving |= row.IsRemoving && row.IsBusy;
        dependant.IsBusy = false;
        Complete(uninstall);

        Assert.True(wasRemoving);
        Assert.Equal((null, false, false), (row.UninstallError, row.IsBusy, row.IsRemoving));
        Assert.All(new[] { row, dependant }, removed => Assert.False(removed.IsInstalled || Directory.Exists(Path.Combine(install.AddOnsPath, removed.FolderName))));
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_uninstall_that_grew_while_it_waited_asks_again(bool confirmedAgain) => session.Run(() =>
    {
        using var host = session.NewHost();
        using var install = NewInstall(host.Services, (_, _) => Task.FromResult(true), Base);
        var store = host.Services.GetRequiredService<AppStateStore>();
        var row = install.AddonRows.Single(row => row.AddonId == "base");
        var dependant = install.AddonRows.Single(row => row.AddonId == "extra");
        Assert.False(dependant.IsInstalled);
        var warnings = new List<string>();
        install.ConfirmCascadeUninstall = (_, _, _, warning) =>
        {
            warnings.Add(warning);
            return Task.FromResult(confirmedAgain);
        };
        row.StatusMessage = "Installing Extra";
        row.IsBusy = true;

        var uninstall = row.UninstallCommand.ExecuteAsync(null);
        Assert.Equal("Uninstalling once Base finishes updating.", row.StatusMessage);
        Assert.Empty(warnings);
        WriteFolder(install, "Extra");
        WriteFolder(install, "BaseData");
        Record(store, install, "base", "Base", "BaseData");
        Complete(dependant.RefreshInstalledVersionAsync());
        row.StatusMessage = "Update failed.";
        row.IsBusy = false;
        Complete(uninstall);

        Assert.Contains("Extra", Assert.Single(warnings), StringComparison.Ordinal);
        Assert.Equal(confirmedAgain ? 0 : 3, Directory.GetDirectories(install.AddOnsPath).Length);
        Assert.Equal(confirmedAgain ? null : "Update failed.", row.StatusMessage);
    });

    [Fact]
    public void A_waited_uninstall_leaves_no_status_from_the_update_it_waited_for() => session.Run(() =>
    {
        using var host = session.NewHost();
        using var install = NewInstall(host.Services, (_, _) => Task.FromResult(true));
        var row = install.AddonRows.Single(row => row.AddonId == "base");
        row.StatusMessage = "Installing Extra";
        row.IsBusy = true;

        var uninstall = row.UninstallCommand.ExecuteAsync(null);
        row.IsBusy = false;
        Complete(uninstall);

        Assert.Equal((null, false), (row.StatusMessage, row.IsInstalled));
    });

    [Fact]
    public void A_shared_folder_goes_with_the_last_addon_that_lists_it() => session.Run(() =>
    {
        using var host = session.NewHost();
        using var install = NewInstall(host.Services, (_, _) => Task.FromResult(true));
        var store = host.Services.GetRequiredService<AppStateStore>();
        WriteFolder(install, "Shared");
        Record(store, install, "base", "Base", "Shared");
        Record(store, install, "extra", "Extra", "Shared");
        bool Exists(string folder) => Directory.Exists(Path.Combine(install.AddOnsPath, folder));

        Complete(install.AddonRows.Single(row => row.AddonId == "extra").UninstallCommand.ExecuteAsync(null));
        Assert.Equal((false, true), (Exists("Extra"), Exists("Shared")));

        Complete(install.AddonRows.Single(row => row.AddonId == "base").UninstallCommand.ExecuteAsync(null));
        Assert.Equal((false, false), (Exists("Base"), Exists("Shared")));
    });

    private static void WriteFolder(WowInstallViewModel install, string folder)
    {
        var path = Directory.CreateDirectory(Path.Combine(install.AddOnsPath, folder)).FullName;
        File.WriteAllText(Path.Combine(path, folder + ".toc"), "## Interface: 11507\n## Version: 1.0.0\n");
    }

    private static void Record(AppStateStore store, WowInstallViewModel install, string id, params string[] folders) => store.Update(state =>
    {
        state.Installs[AppStateStore.Key(install.FlavourPath, id)] = new InstalledAddonRecord("1.0.0", "release", null, Folders: folders);
        return state;
    });

    [Fact]
    public void A_burst_of_row_changes_does_not_recompute_the_summary_per_row() => session.Run(() =>
    {
        using var world = new UiPathWorld(session, "burst");
        var rows = world.Main.Installs.SelectMany(install => install.AddonRows).ToList();
        Assert.True(rows.Count > 5);
        AvaloniaSession.WaitFor(() => !world.Main.IsAnyRowBusy);
        var recomputed = 0;
        world.Main.PropertyChanged += (_, e) => recomputed += e.PropertyName == nameof(MainViewModel.InstallCount) ? 1 : 0;

        foreach (var row in rows)
        {
            row.IsBusy = true;
        }

        Assert.Equal(0, recomputed);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.InRange(recomputed, 1, 3);
        Assert.True(world.Main.IsAnyRowBusy);
        foreach (var row in rows)
        {
            row.IsBusy = false;
        }
    });

    [Fact]
    public void A_banner_pass_with_nothing_new_keeps_the_banners_in_place() => session.Run(() =>
    {
        using var world = new UiPathWorld(session, "banner-pass");
        world.Main.ApplyBannersPreview([new Banner("news", 1, "info", "New", Actions: [new BannerAction("Details", "open_url", "https://example.test/")])]);
        var before = world.Main.Banners.ToList();
        Assert.Contains(before, banner => banner.Id == "news");

        world.Main.ApplyBannersPreview([new Banner("news", 1, "info", "New", Actions: [new BannerAction("Details", "open_url", "https://example.test/")])]);
        Assert.Equal(before, world.Main.Banners);

        world.Main.ApplyBannersPreview([new Banner("news", 1, "info", "Newer")]);
        Assert.Equal("Newer", world.Main.Banners.Single(banner => banner.Id == "news").Title);
    });

    [Fact]
    public void A_batch_of_installs_asks_the_api_once() => session.Run(() =>
    {
        using var world = new UiPathWorld(session, "batch-auth");
        var main = world.Main;
        var install = main.Installs[0];
        var addon = install.AddonRows.First(row => row.AddonId == "steward").Addon;
        typeof(MainViewModel).GetField("_authorizedAt", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(main, default(DateTimeOffset));
        var before = AuthRequests(world);

        var batch = Task.WhenAll(Enumerable.Range(0, 8).Select(_ => EnsureAuthorized(main, install, addon)));
        AvaloniaSession.WaitFor(() => batch.IsCompleted);
        Complete(EnsureAuthorized(main, install, addon));
        Assert.All(batch.Result, Assert.True);
        Assert.Equal(before + 1, AuthRequests(world));
    });

    [Fact]
    public async Task A_failed_background_task_is_logged_and_a_cancelled_one_is_not()
    {
        var logger = new RecordingLogger();
        Task.FromException(new InvalidOperationException("boom")).LogFailures(logger, "Journey upload");
        Task.FromCanceled(new CancellationToken(true)).LogFailures(logger, "Search");
        await Task.CompletedTask;

        Assert.Contains("Journey upload failed", Assert.Single(logger.Messages), StringComparison.Ordinal);
    }

    private static int AuthRequests(UiPathWorld world) => world.Api.Requests.Count(request => request.EndsWith("/api/me", StringComparison.Ordinal));

    private static Task<bool> EnsureAuthorized(MainViewModel main, WowInstallViewModel install, ManagedAddon addon) =>
        (Task<bool>)typeof(MainViewModel).GetMethod("EnsureAuthorizedForAddonAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(main, [install.FlavourPath, addon, CancellationToken.None])!;

    private static void Complete(Task task)
    {
        AvaloniaSession.WaitFor(() => task.IsCompleted);
        Assert.True(task.IsCompletedSuccessfully, task.Exception?.ToString());
    }

    private WowInstallViewModel NewInstall(IServiceProvider services, Func<ManagedAddon, CancellationToken, Task<bool>> ensureAuthorized, params ManagedAddon[] onDisk)
    {
        var path = Path.Combine(session.NewFolder(), "_forever_");
        var install = new WowInstall(Path.GetDirectoryName(path)!, "_forever_", path, Path.Combine(path, "Interface", "AddOns"), "wowf", "1.0.0.1", "World of Warcraft: Forever");
        foreach (var addon in onDisk.Length > 0 ? onDisk : [Base, Extra])
        {
            var folder = Directory.CreateDirectory(Path.Combine(install.AddOnsPath, addon.FolderName)).FullName;
            File.WriteAllText(Path.Combine(folder, addon.FolderName + ".toc"), "## Interface: 11507\n## Version: 1.0.0\n");
        }

        var viewModel = new WowInstallViewModel(
            install, "Forever", "Forever", [], (_, _) => [], (_, _) => Task.FromResult<IReadOnlyList<ProviderAddonRecord>>([]), (_, _) => false, (_, _) => { },
            _ => Task.FromResult(true), services.GetRequiredService<AddonUpdater>(), services.GetRequiredService<AppStateStore>(), ensureAuthorized,
            () => false, _ => { }, (_, _, _, _) => Task.FromResult(true), _ => { }, _ => { }, (_, _) => Task.CompletedTask, (_, _, _, _, _, _) => Task.CompletedTask,
            services.GetRequiredService<AvaloniaPlatform>(), NullLogger.Instance)
        {
            ConfirmCascadeUninstall = (_, _, _, _) => Task.FromResult(true),
        };
        viewModel.SyncAddons([Base, Extra]);
        viewModel.SetIsAdmin(_ => true);
        viewModel.ApplyStatus(
            new[] { Base, Extra }.ToDictionary(addon => addon.Id, addon => new AddonChannelStatus(
                new Dictionary<string, AddonRelease?> { ["release"] = new AddonRelease("2.0.0", $"https://example.test/{addon.Id}.zip", "00", 1, DateTimeOffset.UnixEpoch) }, "release", null)),
            false);
        return viewModel;
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}
