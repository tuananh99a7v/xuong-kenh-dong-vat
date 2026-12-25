using System.Net;
using System.Text.Json.Serialization;
using System.Web;
using Microsoft.Extensions.Options;
using Refit;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Services.Platforms;

internal interface IGoogleOAuthApi
{
    [Post("/token")]
    Task<GoogleTokenResponse> ExchangeAsync([Body(BodySerializationMethod.UrlEncoded)] Dictionary<string, string> form, CancellationToken ct);

    [Post("/revoke")]
    Task RevokeAsync([Body(BodySerializationMethod.UrlEncoded)] Dictionary<string, string> form, CancellationToken ct);
}

internal interface IYouTubeDataApi
{
    [Get("/youtube/v3/channels?part=snippet&mine=true")]
    Task<YouTubeChannelListResponse> MyChannelAsync([Header("Authorization")] string bearer, CancellationToken ct);
}

internal record GoogleTokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken,
    [property: JsonPropertyName("expires_in")] int ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("scope")] string Scope);

internal record YouTubeChannelListResponse(List<YouTubeChannel> Items);
internal record YouTubeChannel(string Id, YouTubeChannelSnippet Snippet);
internal record YouTubeChannelSnippet(string Title);

/// <summary>Quyền xin theo docs/07 mục 1: tải lên, sửa video và đọc số liệu Analytics.</summary>
internal class YouTubeAuth(IGoogleOAuthApi oauth, IYouTubeDataApi data, IOptions<GoogleOptions> options, TimeProvider clock) : IPlatformAuth
{
    private readonly GoogleOptions _options = options.Value;

    public Platform Platform => Platform.YouTube;
    public string RedirectUri => _options.RedirectUri;
    public List<string> RequiredScopes { get; } =
    [
        "https://www.googleapis.com/auth/youtube.upload",
        "https://www.googleapis.com/auth/youtube.force-ssl",
        "https://www.googleapis.com/auth/yt-analytics.readonly",
    ];

    public string ComputeCodeChallenge(string codeVerifier) => Pkce.ChallengeForGoogle(codeVerifier);

    public string BuildAuthorizeUrl(string state, string codeChallenge, string redirectUri)
    {
        var query = HttpUtility.ParseQueryString("");
        query["client_id"] = _options.ClientId;
        query["redirect_uri"] = redirectUri;
        query["response_type"] = "code";
        query["scope"] = string.Join(' ', RequiredScopes);
        query["access_type"] = "offline";
        query["prompt"] = "consent";
        query["state"] = state;
        query["code_challenge"] = codeChallenge;
        query["code_challenge_method"] = "S256";
        return $"{_options.AuthorizeUrl}?{query}";
    }

    public async Task<OAuthTokens> ExchangeCodeAsync(string code, string codeVerifier, string redirectUri, CancellationToken ct)
    {
        var form = new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["redirect_uri"] = redirectUri,
            ["grant_type"] = "authorization_code",
            ["code_verifier"] = codeVerifier,
        };
        var response = await CallTokenEndpointAsync(form, ct);
        return ToTokens(response);
    }

    public async Task<OAuthTokens> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var form = new Dictionary<string, string>
        {
            ["refresh_token"] = refreshToken,
            ["client_id"] = _options.ClientId,
            ["client_secret"] = _options.ClientSecret,
            ["grant_type"] = "refresh_token",
        };
        // Google thường không gửi lại refresh_token khi gia hạn; ToTokens để null thì chỗ gọi tự biết giữ nguyên bản cũ.
        return ToTokens(await CallTokenEndpointAsync(form, ct));
    }

    public async Task RevokeAsync(string accessToken, CancellationToken ct)
    {
        await oauth.RevokeAsync(new Dictionary<string, string> { ["token"] = accessToken }, ct);
    }

    public async Task<PlatformChannel?> GetChannelAsync(string accessToken, CancellationToken ct)
    {
        var response = await data.MyChannelAsync($"Bearer {accessToken}", ct);
        var channel = response.Items.FirstOrDefault();
        return channel is null ? null : new PlatformChannel(channel.Id, channel.Snippet.Title);
    }

    private async Task<GoogleTokenResponse> CallTokenEndpointAsync(Dictionary<string, string> form, CancellationToken ct)
    {
        try
        {
            return await oauth.ExchangeAsync(form, ct);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.BadRequest && (ex.Content ?? "").Contains("invalid_grant", StringComparison.Ordinal))
        {
            throw new PlatformNeedsLoginException("Google từ chối gia hạn, cần nối lại tài khoản");
        }
    }

    private OAuthTokens ToTokens(GoogleTokenResponse response) => new(
        response.AccessToken,
        response.RefreshToken,
        clock.GetUtcNow().AddSeconds(response.ExpiresIn),
        null,
        [.. response.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries)]);
}
