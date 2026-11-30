using Avalonia.Controls;

using Steward.App.Services;
using Steward.Desktop.Views;

using static Steward.Desktop.Tests.UiPaths.UiPathWorld;

namespace Steward.Desktop.Tests.UiPaths;

public sealed class GuidesPaths(AvaloniaSession session)
{
    private static readonly (int Id, string Scenario, string Expected)[] PageScenarios =
    [
        (114, "none", "No guides on this account"),
        (115, "expired", "Forever Leveling Guide - Both Factions"),
        (116, "current", "Mists of Pandaria Guide - Bundle"),
        (117, "downloading", "Downloading"),
        (118, "written", "Written · imports on next login or /reload"),
        (119, "failed", "Failed"),
        (120, "newer", "Needs a newer guide"),
        (121, "unfinished", "Not finished"),
        (122, "ingame", "Up to date"),
    ];

    [Fact]
    public void P114_P122_X1_guides_previews() => session.Run(() =>
    {
        using var world = new UiPathWorld(session, "guides-previews");

        world.Step("X1", "guides loading row", () =>
        {
            GuidesPreview.Apply(world.Main, "loading");
            world.Navigate("Guides");
            Assert.Contains("Loading your guides from RestedXP…", Text(world.Window.CurrentPage!), StringComparison.Ordinal);
        });

        foreach (var (id, scenario, expected) in PageScenarios)
        {
            world.Step(id, $"guides preview {scenario}", () =>
            {
                GuidesPreview.Apply(world.Main, scenario);
                Pump();
                Assert.IsType<GuidesPage>(world.Window.CurrentPage);
                Assert.Contains(expected, Text(world.Window.CurrentPage!), StringComparison.Ordinal);
                if (scenario == "expired")
                {
                    Assert.True(world.ByName<Control>("SessionExpiredBar").IsEffectivelyVisible);
                }
            });
        }
    });
}
