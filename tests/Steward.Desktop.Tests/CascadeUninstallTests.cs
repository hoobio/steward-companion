using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FluentAvalonia.UI.Controls;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Steward.App.ViewModels;
using Steward.Core;
using Steward.Desktop.Services;
using Steward.Desktop.Views;

namespace Steward.Desktop.Tests;

public sealed class CascadeUninstallTests(AvaloniaSession session)
{
    private static ManagedAddon Protected(string id, string name, string folder, bool autoInstall, string? parent, params string[] requires) =>
        new(id, folder, $"https://example.test/{id}/", autoInstall, name, null, AddonCatalogue.ProtectedSource)
        {
            Parent = parent,
            Requires = [.. requires.Select(required => new AddonRequirement(required))],
        };

    private static readonly ManagedAddon[] Catalogue =
    [
        Protected("hoobiscripts", "Hoobi Scripts", "HoobiScripts", false, null),
        Protected("hoobiscripts-actionbars", "Hoobi Scripts: ActionBars", "HoobiScripts_ActionBars", false, "hoobiscripts", "hoobiscripts"),
        Protected("hoobiscripts-navigation", "Hoobi Scripts: Navigation", "HoobiScripts_Navigation", true, "hoobiscripts", "hoobiscripts"),
        Protected("steward-writs", "Hoobi Scripts: Writs", "StewardWrits", true, "hoobiscripts", "hoobiscripts", "hoobiscripts-navigation"),
        Protected("hoobiscripts-gathering", "Hoobi Scripts: Gathering", "HoobiScripts_Gathering", true, "hoobiscripts", "hoobiscripts", "hoobiscripts-navigation"),
    ];

    private static readonly Dictionary<string, string> Channels = new()
    {
        ["hoobiscripts-navigation"] = "pre-release",
        ["steward-writs"] = "pre-release",
        ["hoobiscripts-gathering"] = "release",
    };

    private static byte[] Zip(string folder)
    {
        using var stream = new MemoryStream();
        using (var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var writer = new StreamWriter(archive.CreateEntry($"{folder}/{folder}.toc").Open()))
            {
                writer.Write("## Interface: 11507\n## Version: 2.0.0\n");
            }

            using var theme = new StreamWriter(archive.CreateEntry($"{folder}/Core/Theme.lua").Open());
            theme.Write("as served\n");
        }

        return stream.ToArray();
    }

    private sealed class ZipHandler(IReadOnlyDictionary<string, byte[]> zips, List<string> requested) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            lock (requested)
            {
                requested.Add(url);
            }

            return Task.FromResult(zips.TryGetValue(url, out var zip)
                ? new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(zip) }
                : new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
        }
    }

    [Fact]
    public void Undo_after_a_cascade_reinstalls_exactly_the_removed_addons_on_their_channels_and_clears_the_banner() => session.Run(() =>
    {
        var zips = Catalogue.Where(addon => Channels.ContainsKey(addon.Id))
            .ToDictionary(addon => $"https://example.test/{addon.Id}/{Channels[addon.Id]}.zip", addon => Zip(addon.FolderName));
        var requested = new List<string>();
        using var host = session.NewHost(() => new ZipHandler(zips, requested));
        var services = host.Services;
        var main = services.GetRequiredService<MainViewModel>();
        var store = services.GetRequiredService<AppStateStore>();
        var path = Path.Combine(session.NewFolder(), "_forever_");
        var install = new WowInstall(Path.GetDirectoryName(path)!, "_forever_", path, Path.Combine(path, "Interface", "AddOns"), "wowf", "1.0.0.1", "World of Warcraft: Forever");
        foreach (var addon in Catalogue)
        {
            var folder = Directory.CreateDirectory(Path.Combine(install.AddOnsPath, addon.FolderName)).FullName;
            File.WriteAllText(Path.Combine(folder, addon.FolderName + ".toc"), "## Interface: 11507\n## Version: 1.0.0\n");
        }

        var viewModel = new WowInstallViewModel(
            install, "Forever", "Forever", [], (_, _) => [], (_, _) => Task.FromResult<IReadOnlyList<ProviderAddonRecord>>([]), (_, _) => false, (_, _) => { },
            _ => Task.FromResult(true), services.GetRequiredService<AddonUpdater>(), store, (_, _) => Task.FromResult(true),
            () => false, _ => { }, (_, _, _, _) => Task.FromResult(true), _ => { }, _ => { }, (_, _) => Task.CompletedTask, (_, _, _, _, _, _) => Task.CompletedTask,
            services.GetRequiredService<AvaloniaPlatform>(), NullLogger.Instance);
        viewModel.ConfirmCascadeUninstall = (_, _, _, _) => Task.FromResult(true);
        viewModel.AddonsUninstalled = main.ShowUninstallUndo;
        viewModel.SyncAddons(Catalogue);
        viewModel.ApplyStatus(
            Catalogue.ToDictionary(
                addon => addon.Id,
                addon =>
                {
                    var channel = Channels.GetValueOrDefault(addon.Id, "pre-release");
                    var zip = $"https://example.test/{addon.Id}/{channel}.zip";
                    var sha = zips.TryGetValue(zip, out var bytes) ? Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)) : "00";
                    return new AddonChannelStatus(new Dictionary<string, AddonRelease?> { [channel] = new AddonRelease("2.0.0", zip, sha, 1, DateTimeOffset.UnixEpoch) }, channel, null);
                }),
            false);
        var navigation = viewModel.AddonRows.Single(row => row.AddonId == "hoobiscripts-navigation");

        navigation.UninstallCommand.Execute(null);
        AvaloniaSession.WaitFor(() => main.Banners.Any(banner => banner.Id == "uninstall-undo"));
        var banner = main.Banners.Single(banner => banner.Id == "uninstall-undo");
        Assert.All(Channels.Keys, id => Assert.False(viewModel.AddonRows.Single(row => row.AddonId == id).IsInstalled, id));
        Assert.Equal(["Undo"], banner.Actions.Select(action => action.Label));

        banner.Actions[0].Command.Execute(null);
        AvaloniaSession.WaitFor(() => Channels.Keys.All(id => viewModel.AddonRows.Single(row => row.AddonId == id).IsInstalled) && !viewModel.AddonRows.Any(row => row.IsBusy));

        Assert.Equal([.. zips.Keys.Order()], requested.Where(url => url.EndsWith(".zip", StringComparison.Ordinal)).Order());
        Assert.DoesNotContain(main.Banners, shown => shown.Id == "uninstall-undo");
        var state = store.Load();
        Assert.All(Channels, pair => Assert.Equal(("2.0.0", pair.Value), (state.Installs[AppStateStore.Key(install.FlavourPath, pair.Key)].Version, state.Installs[AppStateStore.Key(install.FlavourPath, pair.Key)].Channel)));
        Assert.All(Channels.Keys, id => Assert.True(File.Exists(Path.Combine(install.AddOnsPath, Catalogue.Single(addon => addon.Id == id).FolderName, Catalogue.Single(addon => addon.Id == id).FolderName + ".toc")), id));
        Assert.All(Channels.Keys, id => Assert.Equal("as served\n", File.ReadAllText(Path.Combine(install.AddOnsPath, Catalogue.Single(addon => addon.Id == id).FolderName, "Core", "Theme.lua"))));
        Assert.Equal("1.0.0", viewModel.AddonRows.Single(row => row.AddonId == "hoobiscripts-actionbars").InstalledVersion);
    });

    [Fact]
    public void A_required_sub_addon_uninstalls_with_every_installed_dependant_after_a_warning_naming_them() => session.Run(() =>
    {
        using var host = session.NewHost();
        var services = host.Services;
        var window = services.GetRequiredService<MainWindow>();
        window.Width = 1280;
        window.Height = 820;
        window.Show();
        var path = Path.Combine(session.NewFolder(), "_forever_");
        var install = new WowInstall(Path.GetDirectoryName(path)!, "_forever_", path, Path.Combine(path, "Interface", "AddOns"), "wowf", "1.0.0.1", "World of Warcraft: Forever");
        foreach (var addon in Catalogue)
        {
            var folder = Directory.CreateDirectory(Path.Combine(install.AddOnsPath, addon.FolderName)).FullName;
            File.WriteAllText(Path.Combine(folder, addon.FolderName + ".toc"), "## Interface: 11507\n## Version: 1.0.0\n");
        }

        var viewModel = new WowInstallViewModel(
            install, "Forever", "Forever", [], (_, _) => [], (_, _) => Task.FromResult<IReadOnlyList<ProviderAddonRecord>>([]), (_, _) => false, (_, _) => { },
            _ => Task.FromResult(true), services.GetRequiredService<AddonUpdater>(), services.GetRequiredService<AppStateStore>(), (_, _) => Task.FromResult(true),
            () => false, _ => { }, (_, _, _, _) => Task.FromResult(true), _ => { }, _ => { }, (_, _) => Task.CompletedTask, (_, _, _, _, _, _) => Task.CompletedTask,
            services.GetRequiredService<AvaloniaPlatform>(), NullLogger.Instance);
        IReadOnlyList<AddonRowViewModel>? removed = null;
        viewModel.ConfirmCascadeUninstall = window.ViewModel.ConfirmCascadeUninstallAsync;
        viewModel.AddonsUninstalled = (_, rows) => removed = rows;
        viewModel.SyncAddons(Catalogue);
        var navigation = viewModel.AddonRows.Single(row => row.AddonId == "hoobiscripts-navigation");

        Assert.NotNull(navigation.RequiredBy);
        Assert.True(navigation.UninstallVisibility);

        navigation.UninstallCommand.Execute(null);
        FAContentDialog? dialog = null;
        AvaloniaSession.WaitFor(() => (dialog = window.GetVisualDescendants().OfType<FAContentDialog>().FirstOrDefault(open => open.IsLoaded)) is not null);
        Dispatcher.UIThread.RunJobs();
        var body = string.Join("\n", dialog!.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text));
        Assert.Contains("This also uninstalls Hoobi Scripts: Writs and Hoobi Scripts: Gathering, which need Hoobi Scripts: Navigation.", body, StringComparison.Ordinal);
        if (Environment.GetEnvironmentVariable("STEWARD_CASCADE_PNG") is { Length: > 0 } png)
        {
            window.CaptureRenderedFrame()!.Save(png, PngBitmapEncoderOptions.Default);
        }

        var primary = dialog!.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PrimaryButton");
        var point = primary.TranslatePoint(new Point(primary.Bounds.Width / 2, primary.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        AvaloniaSession.WaitFor(() => removed is not null);
        window.Hide();

        Assert.Equal(["hoobiscripts-navigation", "steward-writs", "hoobiscripts-gathering"], removed!.Select(row => row.AddonId));
        Assert.All(removed!, row => Assert.False(Directory.Exists(Path.Combine(install.AddOnsPath, row.FolderName)), row.AddonId));
        Assert.True(Directory.Exists(Path.Combine(install.AddOnsPath, "HoobiScripts_ActionBars")));
        var state = services.GetRequiredService<AppStateStore>().Load();
        Assert.All(removed!, row => Assert.True(AddonGroups.IsOffered(state, row.Key), row.AddonId));
    });
}
