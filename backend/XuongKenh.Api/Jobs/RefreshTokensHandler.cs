using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Platforms;

namespace XuongKenh.Api.Jobs;

/// <summary>Mỗi đêm 04:00: gia hạn mọi tài khoản đang Active, để sớm thấy tài khoản bị thu hồi quyền
/// (chuyển NeedsLogin) thay vì chỉ phát hiện lúc đăng thật.</summary>
public class RefreshTokensHandler(AppDbContext db, PlatformTokenService tokens) : IJobHandler
{
    public static string Type => "RefreshTokens";
    public static int MaxAttempts => 1;

    public async Task<object?> RunAsync(JobContext job, CancellationToken ct)
    {
        var ids = await db.ConnectedAccounts.AsNoTracking()
            .Where(x => x.Status == AccountStatus.Active).Select(x => x.Id).ToListAsync(ct);

        var refreshed = 0;
        var failed = 0;
        for (var i = 0; i < ids.Count; i++)
        {
            job.Report(ids.Count == 0 ? 100 : i * 100 / ids.Count, $"Gia hạn tài khoản {i + 1} trên {ids.Count}");
            try
            {
                await tokens.ForceRefreshAsync(ids[i], ct);
                refreshed++;
            }
            catch (PlatformNeedsLoginException)
            {
                failed++;
            }
        }

        job.Report(100, "Xong");
        return new { refreshed, failed };
    }
}
