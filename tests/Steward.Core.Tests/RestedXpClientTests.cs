using System.Net;
using System.Text;

namespace Steward.Core.Tests;

public sealed class RestedXpClientTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? RequestUrl { get; private set; }

        public string? CookieHeader { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUrl = request.RequestUri?.ToString();
            CookieHeader = request.Headers.TryGetValues("Cookie", out var values) ? string.Join("; ", values) : null;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }

    private static (RestedXpClient Client, StubHandler Handler) ClientFor(HttpStatusCode status, string body)
    {
        var handler = new StubHandler(status, body);
        return (new RestedXpClient(new HttpClient(handler), "https://account.example.com", "https://guides.example.com"), handler);
    }

    [Fact]
    public async Task GetProductsAsync_SendsTheAccessTokenCookie()
    {
        var (client, handler) = ClientFor(HttpStatusCode.OK, """[{"productName":"Guide","productImageUrl":null}]""");

        var products = await client.GetProductsAsync("access", TestContext.Current.CancellationToken);

        Assert.Equal("Guide", Assert.Single(products).ProductName);
        Assert.Equal("https://account.example.com/user-products", handler.RequestUrl);
        Assert.Contains("%22token%22%3A%22access%22", handler.CookieHeader, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTimestampsAsync_Unauthorized_ThrowsSessionExpired()
    {
        var (client, _) = ClientFor(HttpStatusCode.Unauthorized, "{}");

        await Assert.ThrowsAsync<RestedXpSessionExpiredException>(
            () => client.GetTimestampsAsync("stale", TestContext.Current.CancellationToken));
    }

    [Fact]
    public void BuildCookie_CarriesTheAccessTokenAndNoRefreshToken_ExpiresIn30Days()
    {
        var cookie = Uri.UnescapeDataString(RestedXpClient.BuildCookie("access")["rxp_cross_auth_token=".Length..]);

        Assert.Contains("\"token\":\"access\"", cookie, StringComparison.Ordinal);
        Assert.Contains("\"refreshToken\":\"\"", cookie, StringComparison.Ordinal);
        var expiresAt = DateTimeOffset.FromUnixTimeMilliseconds(
            long.Parse(cookie.Split("\"expiresAt\":")[1].TrimEnd('}'), System.Globalization.CultureInfo.InvariantCulture));
        Assert.InRange(expiresAt - DateTimeOffset.UtcNow, TimeSpan.FromDays(29.9), TimeSpan.FromDays(30));
    }
}
