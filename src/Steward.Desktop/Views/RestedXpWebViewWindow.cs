using System.Text.Json;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

using Steward.App.ViewModels;
using Steward.Core;

namespace Steward.Desktop.Views;

public sealed class RestedXpWebViewWindow : Window
{
    private const string LoginUrl = "https://login.restedxp.com/";
    private const string LoginHost = "login.restedxp.com";
    private const string AccountHost = "account.restedxp.com";
    private const string CookieName = "rxp_cross_auth_token";
    private const string CookieDomain = "restedxp.com";
    private static readonly TimeSpan SilentTimeout = TimeSpan.FromSeconds(30);

    private readonly NativeWebView _webView = new();
    private readonly CheckBox _remember = new()
    {
        Content = RestedXpViewModel.RememberLabel,
        Margin = new Thickness(16, 10),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private readonly TextBox _secret = new()
    {
        PasswordChar = '•',
        PlaceholderText ="Authenticator secret or otpauth:// link (optional)",
        Margin = new Thickness(16, 0, 16, 10),
    };

    private readonly TaskCompletionSource<RestedXpSignInResult> _result = new();
    private readonly RestedXpCredentials? _saved;
    private readonly bool _silent;
    private RestedXpCredentials? _typed;
    private bool _reading;
    private readonly TaskCompletionSource _needsUser = new();
    private bool _codeSent;
    private bool _revealed;

    public RestedXpWebViewWindow(RestedXpCredentials? saved, bool silent)
    {
        _saved = saved;
        _silent = silent;
        Title = "Sign in to RestedXP";
        Width = 520;
        Height = 760;
        _remember.IsChecked = saved is not null;
        _secret.Text = saved?.TotpSecret;
        _secret.IsVisible = Remember;
        _remember.IsCheckedChanged += (_, _) => _secret.IsVisible = Remember;
        var bar = new StackPanel { Children = { _remember, _secret } };
        DockPanel.SetDock(bar, Dock.Bottom);
        Content = new DockPanel { Children = { bar, _webView } };
        if (silent)
        {
            ShowActivated = false;
            ShowInTaskbar = false;
            Topmost = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }

        _webView.NavigationStarted += (_, e) => TryHarvestOnAccountHost(e.Request);
        _webView.NavigationCompleted += (_, e) => OnNavigationCompleted(e.Request);
        _webView.WebMessageReceived += (_, e) => OnMessage(e.Body);
        Closed += (_, _) => _result.TrySetResult(new RestedXpSignInResult(RestedXpSignInOutcome.Cancelled, Remember: Remember));
        Opened += (_, _) => _webView.Source = new Uri(LoginUrl);
    }

    private bool Remember => _remember.IsChecked == true;

    private string? SecretText => Totp.Parse(_secret.Text) is null ? null : _secret.Text!.Trim();

    public static async Task<RestedXpSignInResult> SignInAsync(Window owner, RestedXpCredentials? saved, bool silent)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var window = new RestedXpWebViewWindow(saved, silent);
        if (!silent)
        {
            _ = window.ShowDialog(owner);
            return await window._result.Task.ConfigureAwait(true);
        }

        var right = owner.Screens.All.Count > 0 ? owner.Screens.All.Max(screen => screen.Bounds.Right) : 0;
        window.Position = new PixelPoint(right + 64, 0);
        window.Show();
        await ((Task)Task.WhenAny(window._result.Task, window._needsUser.Task)).WaitAsync(SilentTimeout).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        return window._result.Task.IsCompleted
            ? await window._result.Task.ConfigureAwait(true)
            : new RestedXpSignInResult(
                RestedXpSignInOutcome.NeedsUser,
                Pending: new RestedXpPendingSignIn(() => window.RevealAsync(owner), () => window.Finish(new RestedXpSignInResult(RestedXpSignInOutcome.Cancelled, Remember: true))));
    }

    public static Task<RestedXpSignInResult> ShowPendingPreviewAsync(Window owner) =>
        new RestedXpWebViewWindow(new RestedXpCredentials("adventurer@example.com", "preview"), silent: true).RevealAsync(owner);

    private async Task<RestedXpSignInResult> RevealAsync(Window owner)
    {
        _revealed = true;
        ShowInTaskbar = true;
        var screen = owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary;
        if (screen is not null)
        {
            var size = PixelSize.FromSize(new Size(Width, Height), screen.Scaling);
            Position = new PixelPoint(
                screen.WorkingArea.X + ((screen.WorkingArea.Width - size.Width) / 2),
                screen.WorkingArea.Y + ((screen.WorkingArea.Height - size.Height) / 2));
        }

        if (!IsVisible)
        {
            Show(owner);
        }

        Activate();
        return await _result.Task.ConfigureAwait(true);
    }

    public static string FillScript(RestedXpCredentials? saved, bool submit) =>
        $$"""
        (function () {
          if (window.__stewardRestedXp) { return; }
          window.__stewardRestedXp = true;
          var user = {{JsonSerializer.Serialize(saved?.Username)}};
          var pass = {{JsonSerializer.Serialize(saved?.Password)}};
          var submit = {{(submit ? "true" : "false")}};
          var filled = false, clicked = false;
          function post(message) { if (typeof invokeCSharpAction === 'function') { invokeCSharpAction(JSON.stringify(message)); } }
          function field(name) { return document.querySelector('input[name=' + name + ']'); }
          function set(input, value) {
            if (input.value === value) { return; }
            Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, value);
            input.dispatchEvent(new Event('input', { bubbles: true }));
          }
          document.addEventListener('submit', function () {
            var u = field('username'), p = field('password');
            if (u && p) { post({ kind: 'typed', username: u.value, password: p.value }); }
          }, true);
          var timer = setInterval(function () {
            if (field('code') || field('recoveryCode')) { clearInterval(timer); post({ kind: 'code' }); return; }
            var u = field('username'), p = field('password');
            if (!u || !p) { return; }
            if (!filled && user !== null) { set(u, user); set(p, pass); filled = true; }
            if (!submit) { return; }
            var button = document.querySelector('form.login_content_form button[type=submit]');
            if (!clicked) {
              var token = document.querySelector('input[name="cf-turnstile-response"]');
              if (button && (!document.querySelector('app-turnstile') || (token && token.value))) { button.click(); clicked = true; }
              return;
            }
            var bar = document.querySelector('.mat-mdc-snack-bar-container, mat-snack-bar-container, simple-snack-bar');
            if (button && bar && /invalid|incorrect|wrong|password|credentials/i.test(bar.textContent)) { clearInterval(timer); post({ kind: 'rejected' }); }
          }, 250);
        })();
        """;

    public static string CodeScript(string code) =>
        $$"""
        (function () {
          var input = document.querySelector('input[name=code]');
          if (!input) { return; }
          Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value').set.call(input, {{JsonSerializer.Serialize(code)}});
          input.dispatchEvent(new Event('input', { bubbles: true }));
          input.dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));
          var tries = 0;
          var timer = setInterval(function () {
            var error = document.querySelector('#mfa-error');
            if (error && error.textContent.trim()) {
              clearInterval(timer);
              if (typeof invokeCSharpAction === 'function') { invokeCSharpAction(JSON.stringify({ kind: 'rejected' })); }
            }
            if (++tries > 80) { clearInterval(timer); }
          }, 250);
        })();
        """;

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

    public static (string Kind, RestedXpCredentials? Typed)? ParseMessage(string? body)
    {
        try
        {
            using var document = JsonDocument.Parse(body is { Length: > 0 } && body[0] == '"' ? JsonSerializer.Deserialize<string>(body) ?? string.Empty : body ?? string.Empty);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || StringProperty(root, "kind") is not { } kind)
            {
                return null;
            }

            var typed = StringProperty(root, "username") is { } username && StringProperty(root, "password") is { } password
                ? new RestedXpCredentials(username, password)
                : null;
            return (kind, typed);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? StringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private void Finish(RestedXpSignInResult result)
    {
        if (_result.TrySetResult(result))
        {
            Close();
        }
    }

    private void OnNavigationCompleted(Uri? request)
    {
        if (string.Equals(request?.Host, LoginHost, StringComparison.OrdinalIgnoreCase))
        {
            _ = _webView.InvokeScript(FillScript(_saved, _silent && !_revealed));
        }

        TryHarvestOnAccountHost(request);
    }

    private void OnMessage(string? body)
    {
        switch (ParseMessage(body))
        {
            case ("typed", { } typed):
                _typed = typed;
                break;
            case ("code", _) when !_codeSent && Totp.Parse(SecretText) is { } totp:
                _codeSent = true;
                _ = SubmitCodeAsync(totp);
                break;
            case ("code", _) when _silent:
                _needsUser.TrySetResult();
                break;
            case ("rejected", _) when _silent && !_revealed:
                Finish(new RestedXpSignInResult(RestedXpSignInOutcome.Rejected));
                break;
        }
    }

    private async Task SubmitCodeAsync(Totp totp)
    {
        if (totp.WaitBeforeSubmit(DateTimeOffset.UtcNow) is { } wait && wait > TimeSpan.Zero)
        {
            await Task.Delay(wait).ConfigureAwait(true);
        }

        if (!_result.Task.IsCompleted)
        {
            await _webView.InvokeScript(CodeScript(totp.Code(DateTimeOffset.UtcNow))).ConfigureAwait(true);
        }
    }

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
                Finish(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, harvest, _typed is null ? null : _typed with { TotpSecret = SecretText }, Remember));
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
