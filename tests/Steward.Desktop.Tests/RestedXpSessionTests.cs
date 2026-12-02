using System.Collections.Concurrent;
using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Steward.App.Services;

namespace Steward.Desktop.Tests;

public sealed class RestedXpSessionTests(AvaloniaSession session)
{
    [Fact]
    public async Task Access_token_from_the_server_is_reused_until_it_expires()
    {
        var requests = new ConcurrentQueue<Uri>();
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(15).ToUnixTimeSeconds();
        using var host = session.NewHost(() => new RestedXpApi(requests, expiresAt));
        var service = host.Services.GetRequiredService<RestedXpService>();
        await service.CompleteSignInAsync("old", "refresh", 0, "hoobi", TestContext.Current.CancellationToken);

        Assert.Equal("fresh", await service.AcquireAccessTokenAsync(TestContext.Current.CancellationToken));
        Assert.Equal("fresh", await service.AcquireAccessTokenAsync(TestContext.Current.CancellationToken));

        Assert.Single(requests, uri => uri.AbsolutePath.EndsWith("/api/restedxp/token", StringComparison.Ordinal));
    }

    private sealed class RestedXpApi(ConcurrentQueue<Uri> requests, long expiresAt) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            requests.Enqueue(request.RequestUri!);
            return Task.FromResult(request.RequestUri!.AbsolutePath switch
            {
                var path when path.EndsWith("/api/restedxp/session", StringComparison.Ordinal) => new HttpResponseMessage(HttpStatusCode.NoContent),
                var path when path.EndsWith("/api/restedxp/token", StringComparison.Ordinal) => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{{\"accessToken\":\"fresh\",\"expiresAt\":{expiresAt}}}"),
                },
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            });
        }
    }
}
