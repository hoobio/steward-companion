using System.Text.Json;

using Avalonia.Controls;

using Steward.Core;

namespace Steward.Desktop.Views;

public sealed class RestedXpWebViewWindow : Window
{
    private const string LoginUrl = "https://login.restedxp.com/";
    private const string AccountHost = "account.restedxp.com";
    private const string CookieName = "rxp_cross_auth_token";
    private const string CookieDomain = "restedxp.com";

    private readonly NativeWebView _webView = new();
    private readonly TaskCompletionSource<RestedXpHarvest?> _result = new();
    private bool _reading;

    public RestedXpWebViewWindow()
    {
        Title = "Sign in to RestedXP";
        Width = 520;
        Height = 760;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Content = _webView;
        _webView.NavigationStarted += (_, e) => TryHarvestOnAccountHost(e.Request);
        _webView.NavigationCompleted += (_, e) => TryHarvestOnAccountHost(e.Request);
        Closed += (_, _) => _result.TrySetResult(null);
        Opened += (_, _) => _webView.Source = new Uri(LoginUrl);
    }

    public static async Task<RestedXpHarvest?> SignInAsync(Window owner)
    {
        var window = new RestedXpWebViewWindow();
        _ = window.ShowDialog(owner);
        return await window._result.Task.ConfigureAwait(true);
    }

    public static RestedXpHarvest? ParseCookie(string raw)
    {
        try
        {
            using var document = JsonDocument.Parse(Uri.UnescapeDataString(raw));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("token", out var token) || token.GetString() is not { Length: > 0 } accessToken
                || !root.TryGetProperty("refreshToken", out var refresh) || refresh.GetString() is not { Length: > 0 } refreshToken)
            {
                return null;
            }

            var expiresAt = root.TryGetProperty("expiresAt", out var expires) && expires.TryGetInt64(out var ms) ? ms : 0;
            string? username = null;
            if (root.TryGetProperty("user", out var user) && user.ValueKind == JsonValueKind.Object)
            {
                username = StringProperty(user, "username") ?? StringProperty(user, "email");
            }

            return new RestedXpHarvest(accessToken, refreshToken, expiresAt, username);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or UriFormatException)
        {
            return null;
        }
    }

    public static string? CookieFromDocumentCookie(string? script)
    {
        if (string.IsNullOrEmpty(script))
        {
            return null;
        }

        var text = script.StartsWith('"') ? JsonSerializer.Deserialize<string>(script) ?? string.Empty : script;
        var prefix = CookieName + "=";
        return text.Split(';', StringSplitOptions.TrimEntries)
            .FirstOrDefault(part => part.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
    }

    private static string? StringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private void TryHarvestOnAccountHost(Uri? request)
    {
        if (string.Equals(request?.Host, AccountHost, StringComparison.OrdinalIgnoreCase))
        {
            _ = TryHarvestAsync();
        }
    }

    private async Task TryHarvestAsync()
    {
        if (_reading || _result.Task.IsCompleted)
        {
            return;
        }

        _reading = true;
        try
        {
            if (await ReadCookieAsync().ConfigureAwait(true) is { } raw && ParseCookie(raw) is { } harvest)
            {
                _result.TrySetResult(harvest);
                Close();
            }
        }
        finally
        {
            _reading = false;
        }
    }

    private async Task<string?> ReadCookieAsync()
    {
        if (_webView.TryGetCookieManager() is { } manager)
        {
            var cookies = await manager.GetCookiesAsync().ConfigureAwait(true);
            var cookie = cookies.FirstOrDefault(c =>
                string.Equals(c.Name, CookieName, StringComparison.Ordinal)
                && c.Domain.TrimStart('.').EndsWith(CookieDomain, StringComparison.OrdinalIgnoreCase));
            if (cookie is not null)
            {
                return cookie.Value;
            }
        }

        return CookieFromDocumentCookie(await _webView.InvokeScript("document.cookie").ConfigureAwait(true));
    }
}
