using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Steward.Core;

public sealed class RestedXpSessionExpiredException() : Exception("Your RestedXP session expired. Sign in again.");

public sealed class RestedXpClient
{
    private static readonly TimeSpan OfflineCookieLifetime = TimeSpan.FromDays(30);

    private readonly HttpClient _httpClient;
    private readonly string _accountBaseUrl;
    private readonly string _guidesBaseUrl;

    public RestedXpClient(HttpClient httpClient, string accountBaseUrl, string guidesBaseUrl)
    {
        ArgumentNullException.ThrowIfNull(accountBaseUrl);
        ArgumentNullException.ThrowIfNull(guidesBaseUrl);

        _httpClient = httpClient;
        _accountBaseUrl = accountBaseUrl.TrimEnd('/');
        _guidesBaseUrl = guidesBaseUrl.TrimEnd('/');
    }

    public async Task<IReadOnlyList<RestedXpProduct>> GetProductsAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = Build(HttpMethod.Get, $"{_accountBaseUrl}/user-products", accessToken);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Unauthorized)
        {
            throw new RestedXpSessionExpiredException();
        }

        response.EnsureSuccessStatusCode();
        return await response.Content
            .ReadFromJsonAsync(CompanionJsonContext.Default.RestedXpProductArray, cancellationToken)
            .ConfigureAwait(false) ?? [];
    }

    public async Task<IReadOnlyDictionary<string, long>> GetTimestampsAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = Build(HttpMethod.Get, $"{_guidesBaseUrl}/addon/get-all-timestamps", accessToken);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Unauthorized)
        {
            throw new RestedXpSessionExpiredException();
        }

        response.EnsureSuccessStatusCode();

        var timestamps = await response.Content
            .ReadFromJsonAsync(CompanionJsonContext.Default.RestedXpTimestamps, cancellationToken)
            .ConfigureAwait(false);
        return timestamps?.Timestamps ?? new Dictionary<string, long>();
    }

    public async Task<RestedXpGuide> DownloadGuideAsync(string accessToken, string productName, CancellationToken cancellationToken)
    {
        var url = $"{_guidesBaseUrl}/addon?guideName={Uri.EscapeDataString(productName)}&bundleIndex=0";
        using var request = Build(HttpMethod.Get, url, accessToken);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Unauthorized)
        {
            throw new RestedXpSessionExpiredException();
        }

        response.EnsureSuccessStatusCode();
        var payload = await response.Content
            .ReadFromJsonAsync(CompanionJsonContext.Default.RestedXpGuideResponse, cancellationToken)
            .ConfigureAwait(false);

        return payload?.EncryptedGuides.FirstOrDefault()
            ?? throw new HttpRequestException($"RestedXP returned no guide for {productName}.");
    }

    public static string BuildCookie(string accessToken)
    {
        ArgumentNullException.ThrowIfNull(accessToken);

        var expiresAt = DateTimeOffset.UtcNow.Add(OfflineCookieLifetime);
        var value = JsonSerializer.Serialize(
            new RestedXpCookie(accessToken, string.Empty, [], expiresAt.ToUnixTimeMilliseconds()),
            CompanionJsonContext.Default.RestedXpCookie);
        return $"rxp_cross_auth_token={Uri.EscapeDataString(value)}";
    }

    private static HttpRequestMessage Build(HttpMethod method, string url, string accessToken)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Steward", "1"));
        request.Headers.Add("Cookie", BuildCookie(accessToken));
        return request;
    }
}
