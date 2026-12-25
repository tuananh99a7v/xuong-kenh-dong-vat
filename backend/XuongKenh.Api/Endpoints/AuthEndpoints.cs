using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuth(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/auth");

        group.MapGet("/state", async (AppDbContext db, HttpContext http, CancellationToken ct) =>
        {
            var needsSetup = !await db.Users.AnyAsync(ct);
            UserDto? user = null;
            if (http.User.Identity?.IsAuthenticated == true)
            {
                var id = Guid.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
                var found = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
                if (found is not null) user = UserDto.From(found);
            }
            return new AuthStateDto(needsSetup, user);
        }).AllowAnonymous();

        group.MapPost("/setup", async Task<Results<Ok<UserDto>, Conflict<string>, BadRequest<string>>> (
            SetupRequest request, AppDbContext db, OwnerSetupCode setupCode, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            if (!string.Equals(request.Code.Trim(), setupCode.Code, StringComparison.OrdinalIgnoreCase))
                return TypedResults.BadRequest("Mã tạo chủ kênh không đúng");

            // Khóa để nhiều yêu cầu cùng lúc (mỗi yêu cầu có thể chọn tên đăng nhập khác nhau) chỉ một cái thành công.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(727391)", ct);
            if (await db.Users.AnyAsync(ct))
            {
                await transaction.RollbackAsync(ct);
                return TypedResults.Conflict("Đã có chủ kênh, bạn đăng nhập thay vì tạo mới nhé");
            }

            var now = clock.GetUtcNow();
            var user = new User
            {
                Id = Guid.CreateVersion7(now), Username = request.Username.Trim().ToLowerInvariant(),
                DisplayName = request.DisplayName.Trim(), Role = UserRole.Owner, SessionStamp = Guid.NewGuid(), CreatedAt = now,
            };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);
            db.Users.Add(user);
            AuditLogger.Record(db, clock, user.Id, "user_created", user.Username);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await SignInAsync(http, user);
            return TypedResults.Ok(UserDto.From(user));
        }).AllowAnonymous();

        group.MapPost("/login", async Task<Results<Ok<UserDto>, UnauthorizedHttpResult, ProblemHttpResult>> (
            LoginRequest request, AppDbContext db, LoginAttempts attempts, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            var ip = http.Connection.RemoteIpAddress?.ToString() ?? "?";
            var username = request.Username.Trim().ToLowerInvariant();
            if (attempts.IsBlocked(username, ip))
                return TypedResults.Problem("Sai quá nhiều lần, bạn thử lại sau ít phút nhé", statusCode: StatusCodes.Status429TooManyRequests);

            var user = await db.Users.FirstOrDefaultAsync(x => x.Username == username, ct);
            var result = user is null || user.DisabledAt is not null
                ? PasswordVerificationResult.Failed
                : new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, request.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                attempts.RecordFailure(username, ip);
                // Sai tên hay sai mật khẩu đều báo cùng một câu, không để lộ tên nào có thật.
                AuditLogger.Record(db, clock, user?.Id, "login_failed", username);
                await db.SaveChangesAsync(ct);
                return TypedResults.Unauthorized();
            }

            AuditLogger.Record(db, clock, user!.Id, "login", username);
            await db.SaveChangesAsync(ct);
            await SignInAsync(http, user);
            return TypedResults.Ok(UserDto.From(user));
        }).AllowAnonymous();

        group.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        group.MapPost("/password", async Task<Results<NoContent, BadRequest<string>>> (
            ChangePasswordRequest request, AppDbContext db, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            var id = CurrentUserId(http);
            var user = await db.Users.FirstAsync(x => x.Id == id, ct);
            var hasher = new PasswordHasher<User>();
            if (hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
                return TypedResults.BadRequest("Mật khẩu hiện tại không đúng");

            user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
            user.SessionStamp = Guid.NewGuid();
            AuditLogger.Record(db, clock, user.Id, "password_changed", user.Username);
            await db.SaveChangesAsync(ct);
            // Ký lại phiên hiện tại với session_stamp mới nên vẫn dùng được ngay; chỉ phiên ở máy khác hết hiệu lực.
            await SignInAsync(http, user);
            return TypedResults.NoContent();
        });
    }

    private static async Task SignInAsync(HttpContext http, User user)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("session_stamp", user.SessionStamp.ToString()),
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, new AuthenticationProperties { IsPersistent = true });
    }

    private static Guid CurrentUserId(HttpContext http) => Guid.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
