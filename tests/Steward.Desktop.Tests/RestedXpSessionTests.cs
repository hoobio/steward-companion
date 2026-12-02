using System.Collections.Concurrent;
using System.Net;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Steward.App.Services;
using Steward.App.ViewModels;
using Steward.Core;
using Steward.Desktop.Views;

namespace Steward.Desktop.Tests;

public sealed class RestedXpSessionTests(AvaloniaSession session)
{
    private static readonly RestedXpHarvest Harvest = new("access", "refresh", 0, "hoobi");
    private static readonly RestedXpCredentials Saved = new("hoobi", "pa\"ss</script>", TotpSecret: "GEZDGNBVGY3TQOJQ");

    [Fact]
    public async Task Access_token_from_the_server_is_reused_until_it_expires()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var service = host.Services.GetRequiredService<RestedXpService>();
        await service.CompleteSignInAsync("old", "refresh", 0, "hoobi", TestContext.Current.CancellationToken);

        Assert.Equal("fresh", await service.AcquireAccessTokenAsync(TestContext.Current.CancellationToken));
        Assert.Equal("fresh", await service.AcquireAccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Single(api.Requests, uri => uri.AbsolutePath.EndsWith("/api/restedxp/token", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Manual_sign_in_with_remember_saves_the_typed_credentials_and_clearing_the_box_deletes_them()
    {
        using var host = session.Run(() => session.NewHost(() => new RestedXpApi()));
        var (service, model) = Build(host);
        RestedXpCredentials? offered = null;
        model.ShowWebSignIn = (saved, _) =>
        {
            offered = saved;
            return Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, Harvest, Saved, Remember: true));
        };

        await model.SignInCommand.ExecuteAsync(null);
        Assert.Equal(Saved, service.SavedCredentials);
        Assert.True(model.HasSignedInBefore);

        model.ShowWebSignIn = (saved, _) =>
        {
            offered = saved;
            return Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.Cancelled, Remember: false));
        };
        await model.SignInCommand.ExecuteAsync(null);

        Assert.Equal(Saved, offered);
        Assert.Null(service.SavedCredentials);
    }

    [Fact]
    public async Task Lost_session_signs_in_again_silently_with_the_saved_credentials()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var model = await LostSession(host, api);
        var calls = new List<(RestedXpCredentials? Saved, bool Silent)>();
        model.ShowWebSignIn = (saved, silent) =>
        {
            calls.Add((saved, silent));
            return Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, Harvest, saved, Remember: true));
        };
        api.TokenStatus = HttpStatusCode.OK;

        await model.RefreshSessionAsync();

        Assert.Equal([(Saved, true)], calls);
        Assert.True(model.IsSignedIn);
        Assert.False(model.IsSessionExpired);
    }

    [Fact]
    public async Task Rejected_password_is_marked_failed_and_not_tried_again()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var model = await LostSession(host, api);
        var calls = 0;
        model.ShowWebSignIn = (_, _) =>
        {
            calls++;
            return Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.Rejected));
        };

        await model.RefreshSessionAsync();
        var again = Build(host).Model;
        again.ShowWebSignIn = model.ShowWebSignIn;
        await again.RefreshSessionAsync();

        Assert.Equal(1, calls);
        Assert.True(host.Services.GetRequiredService<RestedXpService>().SavedCredentials!.Failed);
        Assert.True(again.IsSessionExpired);
    }

    [Fact]
    public async Task Code_step_stops_the_silent_sign_in_and_keeps_the_expired_state()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var model = await LostSession(host, api);
        model.ShowWebSignIn = (_, _) => Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.NeedsUser));

        await model.RefreshSessionAsync();

        Assert.False(model.IsSignedIn);
        Assert.True(model.IsSessionExpired);
        Assert.True(model.HasSignedInBefore);
        Assert.Equal(Saved, host.Services.GetRequiredService<RestedXpService>().SavedCredentials);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(9.0, false)]
    [InlineData(9.5, true)]
    [InlineData(12.0, true)]
    public void Renewal_is_due_nine_and_a_half_hours_after_sign_in(double? hoursAgo, bool due)
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(due, RestedXpViewModel.IsRenewalDue(hoursAgo is { } hours ? now.AddHours(-hours) : null, now));
    }

    [Fact]
    public async Task Session_near_its_ten_hour_limit_is_renewed_silently()
    {
        using var host = session.Run(() => session.NewHost(() => new RestedXpApi()));
        var (service, model) = Build(host);
        await service.CompleteSignInAsync("old", "refresh", 0, "hoobi", TestContext.Current.CancellationToken);
        service.RememberCredentials(Saved);
        var store = host.Services.GetRequiredService<AppStateStore>();
        store.Save(store.Load() with { RestedXpSignedInAt = DateTimeOffset.UtcNow.AddHours(-10) });
        model = Build(host).Model;
        var calls = new List<bool>();
        model.ShowWebSignIn = (saved, silent) =>
        {
            calls.Add(silent);
            return Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, Harvest, saved, Remember: true));
        };

        await model.RefreshSessionAsync();

        Assert.Equal([true], calls);
        Assert.False(RestedXpViewModel.IsRenewalDue(service.SignedInAt, DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task Remember_hint_shows_until_credentials_are_saved_and_gives_way_to_the_expired_banner()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var (_, model) = Build(host);
        model.ShowWebSignIn = (_, _) => Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, Harvest, Saved, Remember: false));
        await model.SignInCommand.ExecuteAsync(null);
        Assert.True(model.RememberHintVisibility);
        Assert.Contains($"\"{RestedXpViewModel.RememberLabel}\"", RestedXpViewModel.RememberHint, StringComparison.Ordinal);

        model.ShowWebSignIn = (_, _) => Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, Harvest, Saved, Remember: true));
        await model.SignInCommand.ExecuteAsync(null);
        Assert.False(model.RememberHintVisibility);

        var lost = await LostSession(host, api);
        Assert.False(lost.RememberHintVisibility);
        Assert.DoesNotContain("turn on", lost.SessionExpiredMessage, StringComparison.Ordinal);
        lost.ShowWebSignIn = (_, _) => Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.Cancelled, Remember: false));
        await lost.SignInCommand.ExecuteAsync(null);
        Assert.False(lost.RememberHintVisibility);
        Assert.Contains(RestedXpViewModel.RememberLabel, lost.SessionExpiredMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Step_that_needs_the_user_keeps_the_hidden_sign_in_waiting_until_revealed()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var model = await LostSession(host, api);
        var notified = 0;
        var revealed = 0;
        var opened = 0;
        model.NotifySignInWaiting = () => notified++;
        model.ShowWebSignIn = (_, _) =>
        {
            opened++;
            return Task.FromResult(new RestedXpSignInResult(
                RestedXpSignInOutcome.NeedsUser,
                Pending: new RestedXpPendingSignIn(
                    () =>
                    {
                        revealed++;
                        return Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, Harvest, Saved, Remember: true));
                    },
                    () => throw new InvalidOperationException("closed"))));
        };
        api.TokenStatus = HttpStatusCode.OK;

        await model.RefreshSessionAsync();
        Assert.True(model.IsSignInWaiting);
        Assert.True(model.SessionBannerVisibility);
        Assert.StartsWith(RestedXpViewModel.SignInWaitingText, model.SessionExpiredMessage, StringComparison.Ordinal);
        Assert.Equal(1, notified);

        await model.SignInCommand.ExecuteAsync(null);

        Assert.Equal((1, 1), (opened, revealed));
        Assert.False(model.IsSignInWaiting);
        Assert.True(model.IsSignedIn);
    }

    [Fact]
    public async Task Waiting_sign_in_closes_after_ten_minutes_and_the_manual_sign_in_opens_prefilled()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var model = await LostSession(host, api);
        var now = DateTimeOffset.UnixEpoch.AddYears(56);
        model.Clock = () => now;
        var closed = 0;
        var calls = new List<bool>();
        model.ShowWebSignIn = (saved, silent) =>
        {
            calls.Add(silent);
            return Task.FromResult(silent
                ? new RestedXpSignInResult(RestedXpSignInOutcome.NeedsUser, Pending: new RestedXpPendingSignIn(() => throw new InvalidOperationException("revealed"), () => closed++))
                : new RestedXpSignInResult(RestedXpSignInOutcome.Cancelled, Remember: true));
        };

        await model.RefreshSessionAsync();
        now = now.AddMinutes(9);
        await model.RefreshSessionAsync();
        Assert.Equal((true, 0), (model.IsSignInWaiting, closed));

        now = now.AddMinutes(1);
        await model.RefreshSessionAsync();
        Assert.Equal((false, 1), (model.IsSignInWaiting, closed));
        Assert.True(model.IsSessionExpired);

        await model.SignInCommand.ExecuteAsync(null);
        Assert.Equal([true, false], calls);
    }

    [Fact]
    public async Task Rejected_password_stops_with_no_prompt()
    {
        var api = new RestedXpApi();
        using var host = session.Run(() => session.NewHost(() => api));
        var model = await LostSession(host, api);
        var notified = 0;
        model.NotifySignInWaiting = () => notified++;
        model.ShowWebSignIn = (_, _) => Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.Rejected));

        await model.RefreshSessionAsync();

        Assert.Equal((false, 0), (model.IsSignInWaiting, notified));
    }

    [Fact]
    public async Task Sign_out_deletes_the_credentials_and_the_signed_in_before_flag()
    {
        using var host = session.Run(() => session.NewHost(() => new RestedXpApi()));
        var (service, model) = Build(host);
        model.ShowWebSignIn = (_, _) => Task.FromResult(new RestedXpSignInResult(RestedXpSignInOutcome.SignedIn, Harvest, Saved, Remember: true));
        await model.SignInCommand.ExecuteAsync(null);

        model.SignOutCommand.Execute(null);

        Assert.Null(service.SavedCredentials);
        Assert.False(service.HasSignedInBefore);
        Assert.False(model.HasSignedInBefore);
    }

    [Theory]
    [InlineData("{\"kind\":\"typed\",\"username\":\"hoobi\",\"password\":\"p\"}", "typed", true)]
    [InlineData("\"{\\\"kind\\\":\\\"code\\\"}\"", "code", false)]
    public void Web_message_parses(string body, string kind, bool hasTyped)
    {
        var parsed = RestedXpWebViewWindow.ParseMessage(body);
        Assert.Equal(kind, parsed?.Kind);
        Assert.Equal(hasTyped, parsed?.Typed is not null);
    }

    [Fact]
    public void Fill_script_encodes_the_credentials_as_json_literals()
    {
        var script = RestedXpWebViewWindow.FillScript(Saved, submit: true);

        Assert.Contains("var pass = \"pa\\u0022ss\\u003C/script\\u003E\";", script, StringComparison.Ordinal);
        Assert.Contains("var submit = true;", script, StringComparison.Ordinal);
        Assert.Contains("var user = null;", RestedXpWebViewWindow.FillScript(null, submit: false), StringComparison.Ordinal);
        Assert.DoesNotContain("GEZDGNBV", script, StringComparison.Ordinal);
        Assert.Contains(".set.call(input, \"012345\");", RestedXpWebViewWindow.CodeScript("012345"), StringComparison.Ordinal);
    }

    private (RestedXpService Service, RestedXpViewModel Model) Build(IHost host) => session.Run(() =>
    {
        var service = host.Services.GetRequiredService<RestedXpService>();
        return (service, new RestedXpViewModel(service, () => true, host.Services.GetRequiredService<IUiPlatform>()));
    });

    private async Task<RestedXpViewModel> LostSession(IHost host, RestedXpApi api)
    {
        var service = host.Services.GetRequiredService<RestedXpService>();
        await service.CompleteSignInAsync("old", "refresh", 0, "hoobi", TestContext.Current.CancellationToken);
        service.RememberCredentials(Saved);
        api.TokenStatus = HttpStatusCode.NotFound;
        await Assert.ThrowsAsync<RestedXpSessionExpiredException>(() => service.AcquireAccessTokenAsync(TestContext.Current.CancellationToken));
        var model = Build(host).Model;
        Assert.True(model.IsSessionExpired);
        return model;
    }

    private sealed class RestedXpApi : HttpMessageHandler
    {
        public ConcurrentQueue<Uri> Requests { get; } = new();

        public HttpStatusCode TokenStatus { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Enqueue(request.RequestUri!);
            var expiresAt = DateTimeOffset.UtcNow.AddMinutes(15).ToUnixTimeSeconds();
            return Task.FromResult(request.RequestUri!.AbsolutePath switch
            {
                var path when path.EndsWith("/api/restedxp/session", StringComparison.Ordinal) => new HttpResponseMessage(HttpStatusCode.NoContent),
                var path when path.EndsWith("/api/restedxp/token", StringComparison.Ordinal) && TokenStatus == HttpStatusCode.OK => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{{\"accessToken\":\"fresh\",\"expiresAt\":{expiresAt}}}"),
                },
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            });
        }
    }
}
