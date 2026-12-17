using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Steward.App.Services;
using Steward.Core;
using Steward.Desktop.Views;

namespace Steward.Desktop.Tests;

public sealed class GuidesTests(AvaloniaSession session)
{
    [Theory]
    [InlineData("current")]
    [InlineData("downloading")]
    [InlineData("written")]
    [InlineData("failed")]
    [InlineData("newer")]
    [InlineData("unfinished")]
    [InlineData("expired")]
    [InlineData("waiting")]
    [InlineData("none")]
    [InlineData("loading")]
    public void Guides_page_renders_each_preview_scenario(string scenario) => Render(scenario, window =>
    {
        window.ShowGuidesPreview(scenario);
        Assert.True(window.FindControl<Button>("GuidesItem")!.IsVisible);
        return window.CurrentPage;
    }, page => Assert.IsType<GuidesPage>(page));

    [Theory]
    [InlineData("{\"token\":\"a\",\"refreshToken\":\"r\",\"user\":{\"username\":\"hoobi\",\"email\":\"h@example.com\"},\"expiresAt\":1234}", "a", "r", 1234L, "hoobi")]
    [InlineData("%7B%22token%22%3A%22a%22%2C%22refreshToken%22%3A%22r%22%2C%22user%22%3A%7B%22email%22%3A%22h%40example.com%22%7D%2C%22expiresAt%22%3A5%7D", "a", "r", 5L, "h@example.com")]
    [InlineData("{\"token\":\"a\",\"refreshToken\":\"r\"}", "a", "r", 0L, null)]
    public void Cookie_value_parses_into_a_harvest(string raw, string token, string refreshToken, long expiresAt, string? username) =>
        Assert.Equal(new RestedXpHarvest(token, refreshToken, expiresAt, username), RestedXpWebViewWindow.ParseCookie(raw));

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"token\":\"a\"}")]
    [InlineData("{\"token\":\"\",\"refreshToken\":\"r\"}")]
    public void Unusable_cookie_value_is_not_a_harvest(string raw) => Assert.Null(RestedXpWebViewWindow.ParseCookie(raw));

    [Theory]
    [InlineData("a=1; rxp_cross_auth_token=%7B%7D; b=2", "%7B%7D")]
    [InlineData("\"a=1; rxp_cross_auth_token=x\"", "x")]
    [InlineData("a=1", null)]
    [InlineData(null, null)]
    public void Document_cookie_yields_the_auth_cookie(string? script, string? expected) =>
        Assert.Equal(expected, RestedXpWebViewWindow.CookieFromDocumentCookie(script));

    [Fact]
    public void Sign_in_action_reveals_the_waiting_window_prefilled() => session.Run(() =>
    {
        using var host = session.NewHost();
        var window = host.Services.GetRequiredService<MainWindow>();
        GuidesPreview.Apply(window.ViewModel, "waiting");
        window.Show();
        window.ShowGuidesPreview("waiting");
        Dispatcher.UIThread.RunJobs();

        _ = window.ShowRestedXpSignInAsync();
        Dispatcher.UIThread.RunJobs();

        var revealed = Assert.Single(window.OwnedWindows.OfType<RestedXpWebViewWindow>());
        Assert.True(revealed.IsVisible);
        Assert.False(window.ViewModel.RestedXp.IsSignInWaiting);
        var frame = revealed.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("STEWARD_GUIDES_PNG") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            frame.Save(Path.Combine(directory, "revealed.png"), PngBitmapEncoderOptions.Default);
        }

        revealed.Close();
        window.Hide();
    });

    private void Render(string scenario, Func<MainWindow, object?> show, Action<object?> verify) => session.Run(() =>
    {
        using var host = session.NewHost();
        var window = host.Services.GetRequiredService<MainWindow>();
        GuidesPreview.Apply(window.ViewModel, scenario);
        window.Width = 1280;
        window.Height = 820;
        window.Show();
        var shown = show(window);
        window.Width = 1280;
        window.Height = 820;
        Dispatcher.UIThread.RunJobs();

        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("STEWARD_GUIDES_PNG") is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
            frame.Save(Path.Combine(directory, $"{scenario}.png"), PngBitmapEncoderOptions.Default);
        }

        TextCentring.Verify(window, shown is null ? $"guides {scenario}" : $"sign-in {scenario}");

        verify(shown);
        window.Hide();
    });
}
