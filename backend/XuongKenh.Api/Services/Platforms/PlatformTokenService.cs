using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Services.Platforms;

/// <summary>Lấy access token còn dùng được của một tài khoản đã nối, tự gia hạn khi gần hết hạn. Khóa theo
/// tài khoản bằng pg_advisory_xact_lock để api và worker (hay nhiều yêu cầu cùng lúc) không cùng gia hạn.</summary>
public class PlatformTokenService(AppDbContext db, TokenVault vault, IEnumerable<IPlatformAuth> platforms, TimeProvider clock)
{
    private static readonly TimeSpan RefreshBefore = TimeSpan.FromMinutes(5);

    public async Task<string> GetAccessTokenAsync(ConnectedAccount account, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (account.AccessExpiresAt - now > RefreshBefore) return vault.Unprotect(account.AccessTokenEnc);
        return await RefreshLockedAsync(account.Id, skipIfStillFreshFor: RefreshBefore, ct);
    }

    /// <summary>Gia hạn ngay, kể cả khi còn hạn lâu — dùng cho việc nền RefreshTokens mỗi đêm để sớm phát
    /// hiện tài khoản bị thu hồi quyền thay vì chỉ biết lúc đăng thật.</summary>
    public Task<string> ForceRefreshAsync(Guid accountId, CancellationToken ct) => RefreshLockedAsync(accountId, skipIfStillFreshFor: null, ct);

    private async Task<string> RefreshLockedAsync(Guid accountId, TimeSpan? skipIfStillFreshFor, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({accountId.ToString()}, 0))", ct);

        // Một yêu cầu khác có thể đã gia hạn trong lúc ta chờ khóa; đọc thẳng database không qua theo dõi
        // (AsNoTracking) để chắc chắn thấy đúng bản mới nhất — nếu dùng FirstAsync theo dõi thường, EF trả
        // lại đúng object đã theo dõi từ trước (identity resolution) chứ không nạp lại giá trị mới.
        var currentExpiry = await db.ConnectedAccounts.AsNoTracking()
            .Where(x => x.Id == accountId).Select(x => x.AccessExpiresAt).FirstAsync(ct);
        if (skipIfStillFreshFor is { } margin && currentExpiry - now > margin)
        {
            var current = await db.ConnectedAccounts.AsNoTracking().FirstAsync(x => x.Id == accountId, ct);
            await transaction.CommitAsync(ct);
            return vault.Unprotect(current.AccessTokenEnc);
        }

        var fresh = await db.ConnectedAccounts.FirstAsync(x => x.Id == accountId, ct);
        var auth = platforms.First(x => x.Platform == fresh.Platform);
        try
        {
            var tokens = await auth.RefreshAsync(vault.Unprotect(fresh.RefreshTokenEnc), ct);
            fresh.AccessTokenEnc = vault.Protect(tokens.AccessToken);
            if (tokens.RefreshToken is { Length: > 0 }) fresh.RefreshTokenEnc = vault.Protect(tokens.RefreshToken);
            fresh.AccessExpiresAt = tokens.AccessExpiresAt;
            fresh.Status = AccountStatus.Active;
            fresh.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return tokens.AccessToken;
        }
        catch (PlatformNeedsLoginException)
        {
            fresh.Status = AccountStatus.NeedsLogin;
            fresh.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            throw;
        }
    }
}
