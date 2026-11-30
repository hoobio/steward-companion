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
            () => null, services.GetRequiredService<AvaloniaPlatform>(), NullLogger.Instance);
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
