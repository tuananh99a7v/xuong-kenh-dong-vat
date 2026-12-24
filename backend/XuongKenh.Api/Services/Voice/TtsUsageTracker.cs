using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;

namespace XuongKenh.Api.Services.Voice;

/// <summary>Cộng số ký tự ngay sau mỗi lần gọi thành công, bằng INSERT ... ON CONFLICT DO UPDATE để
/// nhiều lượt gọi cùng lúc vẫn cộng đúng (khóa ở mức dòng của PostgreSQL lo phần đồng thời).</summary>
public static class TtsUsageTracker
{
    public const long AzureFreeTierLimit = 500_000;

    public static Task AddAsync(AppDbContext db, string provider, long characters, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var month = new DateOnly(now.Year, now.Month, 1);
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO tts_usage (provider, month, characters) VALUES ({provider}, {month}, {characters})
            ON CONFLICT (provider, month) DO UPDATE SET characters = tts_usage.characters + {characters}
            """, ct);
    }
}
