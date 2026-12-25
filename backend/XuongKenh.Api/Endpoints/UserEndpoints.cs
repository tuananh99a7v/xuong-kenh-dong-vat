using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Endpoints;

public static class UserEndpoints
{
    public static void MapUsers(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/users").RequireAuthorization("Owner");

        group.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
            await db.Users.AsNoTracking().OrderBy(x => x.CreatedAt).Select(x => UserDto.From(x)).ToListAsync(ct));

        group.MapPost("/", async Task<Results<Ok<UserDto>, Conflict<string>>> (
            CreateUserRequest request, AppDbContext db, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            var username = request.Username.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(x => x.Username == username, ct))
                return TypedResults.Conflict("Tên đăng nhập này đã có người dùng");

            var now = clock.GetUtcNow();
            var user = new User
            {
                Id = Guid.CreateVersion7(now), Username = username, DisplayName = request.DisplayName.Trim(),
                Role = request.Role, SessionStamp = Guid.NewGuid(), CreatedAt = now,
            };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);
            db.Users.Add(user);
            AuditLogger.Record(db, clock, CurrentUserId(http), "user_created", username);
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(UserDto.From(user));
        });

        group.MapPatch("/{id:guid}", async Task<Results<Ok<UserDto>, NotFound>> (
            Guid id, UpdateUserRequest request, AppDbContext db, TimeProvider clock, HttpContext http, CancellationToken ct) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (user is null) return TypedResults.NotFound();

            if (request.DisplayName is not null) user.DisplayName = request.DisplayName.Trim();
            if (request.NewPassword is { Length: > 0 } newPassword)
            {
                user.PasswordHash = new PasswordHasher<User>().HashPassword(user, newPassword);
                user.SessionStamp = Guid.NewGuid();
                AuditLogger.Record(db, clock, CurrentUserId(http), "password_changed", user.Username);
            }
            if (request.IsDisabled is { } disabled && disabled != (user.DisabledAt is not null))
            {
                user.DisabledAt = disabled ? clock.GetUtcNow() : null;
                if (disabled) user.SessionStamp = Guid.NewGuid();
                AuditLogger.Record(db, clock, CurrentUserId(http), disabled ? "user_disabled" : "user_enabled", user.Username);
            }
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(UserDto.From(user));
        });
    }

    private static Guid CurrentUserId(HttpContext http) => Guid.Parse(http.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
