using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Platforms;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Endpoints;

/// <summary>Payload giữ trong cookie mã hóa 10 phút suốt vòng OAuth (docs/08 mục 4), không lưu ở đâu khác.</summary>
internal record OAuthFlowState(Platform Platform, Guid ChannelId, string State, string CodeVerifier);

public static class AccountsEndpoints
{
    private const string FlowCookieName = "xuong-kenh-oauth";
    private const string FlowCookiePurpose = "oauth-flow";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapAccounts(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/accounts");

        group.MapGet("/", async (Guid channelId, AppDbContext db, CancellationToken ct) =>
            await db.ConnectedAccounts.AsNoTracking().Where(x => x.ChannelId == channelId)
                .Select(x => AccountDto.From(x)).ToListAsync(ct));

        group.MapGet("/{platform}/connect", (string platform, Guid channelId, HttpContext http,
            IEnumerable<IPlatformAuth> platforms, IDataProtectionProvider dp) =>
        {
            // {platform} ghi thường chữ đầu trong địa chỉ gọi về đã đăng ký với Google (youTube), còn tên
            // enum C# viết hoa (YouTube); Enum.TryParse mặc định phân biệt hoa thường nên phải tự nới lỏng.
            if (!Enum.TryParse<Platform>(platform, ignoreCase: true, out var parsed)) return Results.NotFound();
            var auth = platforms.FirstOrDefault(x => x.Platform == parsed);
            if (auth is null) return Results.NotFound();

            var state = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            var verifier = Pkce.NewVerifier();
            var challenge = auth.ComputeCodeChallenge(verifier);
            var flow = new OAuthFlowState(parsed, channelId, state, verifier);
            var cookie = dp.CreateProtector(FlowCookiePurpose).Protect(JsonSerializer.Serialize(flow, Json));
            http.Response.Cookies.Append(FlowCookieName, cookie, new CookieOptions
            {
                HttpOnly = true,
                Secure = http.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromMinutes(10),
                Path = "/api/accounts",
            });
            return Results.Redirect(auth.BuildAuthorizeUrl(state, challenge, auth.RedirectUri));
        }).RequireAuthorization("Owner");

        group.MapGet("/{platformRaw}/callback", async Task<Results<Ok<AccountDto>, BadRequest<string>, ProblemHttpResult>> (
            string platformRaw, string? code, string? state, string? error, HttpContext http, AppDbContext db,
            IEnumerable<IPlatformAuth> platforms, IDataProtectionProvider dp, TokenVault vault, TimeProvider clock, CancellationToken ct) =>
        {
            if (!Enum.TryParse<Platform>(platformRaw, ignoreCase: true, out var platform))
                return TypedResults.BadRequest("Không nhận ra nền tảng này");

            var cookie = http.Request.Cookies[FlowCookieName];
            http.Response.Cookies.Delete(FlowCookieName, new CookieOptions { Path = "/api/accounts" });
            if (cookie is null) return TypedResults.BadRequest("Phiên nối tài khoản đã hết hạn, bạn bấm Nối lại nhé");

            OAuthFlowState flow;
            try
            {
                flow = JsonSerializer.Deserialize<OAuthFlowState>(dp.CreateProtector(FlowCookiePurpose).Unprotect(cookie), Json)!;
            }
            catch (CryptographicException)
            {
                return TypedResults.BadRequest("Phiên nối tài khoản không hợp lệ, bạn bấm Nối lại nhé");
            }
            if (flow.Platform != platform || flow.State != state)
                return TypedResults.BadRequest("Phiên nối tài khoản không khớp, bạn bấm Nối lại nhé");

            var auth = platforms.First(x => x.Platform == platform);
            if (error is not null)
                return TypedResults.Problem($"Google từ chối: {error}", statusCode: StatusCodes.Status400BadRequest);

            OAuthTokens tokens;
            try
            {
                tokens = await auth.ExchangeCodeAsync(code!, flow.CodeVerifier, auth.RedirectUri, ct);
            }
            catch (Exception)
            {
                return TypedResults.Problem("Chưa đổi được mã lấy khóa, bạn thử lại nhé", statusCode: StatusCodes.Status400BadRequest);
            }

            var missing = auth.RequiredScopes.Except(tokens.GrantedScopes).ToList();
            if (missing.Count > 0)
                return TypedResults.Problem($"Thiếu quyền: {string.Join(", ", missing)}", statusCode: StatusCodes.Status422UnprocessableEntity);

            var channel = await auth.GetChannelAsync(tokens.AccessToken, ct);
            if (channel is null)
                return TypedResults.Problem("Không thấy kênh nào trong tài khoản Google này", statusCode: StatusCodes.Status422UnprocessableEntity);

            var now = clock.GetUtcNow();
            var account = await db.ConnectedAccounts.FirstOrDefaultAsync(x => x.ChannelId == flow.ChannelId && x.Platform == platform, ct);
            if (account is null)
            {
                account = new ConnectedAccount { Id = Guid.CreateVersion7(now), ChannelId = flow.ChannelId, Platform = platform, CreatedAt = now };
                db.ConnectedAccounts.Add(account);
            }
            account.ExternalId = channel.ExternalId;
            account.DisplayName = channel.DisplayName;
            account.Scopes = tokens.GrantedScopes;
            account.AccessTokenEnc = vault.Protect(tokens.AccessToken);
            if (tokens.RefreshToken is { Length: > 0 }) account.RefreshTokenEnc = vault.Protect(tokens.RefreshToken);
            account.AccessExpiresAt = tokens.AccessExpiresAt;
            account.RefreshExpiresAt = tokens.RefreshExpiresAt;
            account.Status = AccountStatus.Active;
            account.UpdatedAt = now;

            AuditLogger.Record(db, clock, CurrentUserId(http), "account_connected", $"{platform}:{channel.DisplayName}");
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(AccountDto.From(account));
        }).RequireAuthorization("Owner");

        group.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
            Guid id, AppDbContext db, IEnumerable<IPlatformAuth> platforms, TokenVault vault, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            var account = await db.ConnectedAccounts.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (account is null) return TypedResults.NotFound();

            var auth = platforms.First(x => x.Platform == account.Platform);
            try
            {
                await auth.RevokeAsync(vault.Unprotect(account.AccessTokenEnc), ct);
            }
            catch
            {
                // Thu hồi phía nền tảng lỗi cũng vẫn xóa khóa trong app, không để một tài khoản kẹt mãi.
            }

            AuditLogger.Record(db, clock, CurrentUserId(http), "account_disconnected", $"{account.Platform}:{account.DisplayName}");
            db.ConnectedAccounts.Remove(account);
            await db.SaveChangesAsync(ct);
            return TypedResults.NoContent();
        }).RequireAuthorization("Owner");
    }

    private static Guid CurrentUserId(HttpContext http) => Guid.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
