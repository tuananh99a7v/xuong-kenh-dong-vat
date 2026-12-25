using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;

namespace XuongKenh.Api.Services.Ai;

/// <summary>Sổ chi phí AI: giữ chỗ hạn mức tháng trước khi gọi Claude thật (prompt 17 mục 5), ghi lại số
/// token và tiền thật sau khi xong, không bao giờ vượt hạn mức bạn đặt.</summary>
public class AiBudgetService(AppDbContext db, IOptions<ClaudeOptions> options, TimeProvider clock)
{
    private const long LockKey = 481516;
    private const string BudgetKey = "ai.monthlyBudgetUsd";
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(15);

    public async Task<decimal> GetMonthlyBudgetAsync(CancellationToken ct)
    {
        var row = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Key == BudgetKey, ct);
        return row is null ? 5m : JsonSerializer.Deserialize<decimal>(row.Value);
    }

    public async Task SetMonthlyBudgetAsync(decimal monthlyUsd, CancellationToken ct)
    {
        var row = await db.AppSettings.FirstOrDefaultAsync(x => x.Key == BudgetKey, ct);
        var json = JsonSerializer.Serialize(monthlyUsd);
        if (row is null) db.AppSettings.Add(new AppSetting { Key = BudgetKey, Value = json });
        else row.Value = json;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Giữ chỗ hạn mức trước khi gọi Claude thật. Null nghĩa là bị chặn, không được gọi — giao
    /// diện tự chuyển sang hộp chép dán.</summary>
    public async Task<AiRun?> ReserveAsync(AiTask task, Guid? videoId, string model, string promptText, bool needsWeb, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockKey})", ct);

        // Việc Running treo quá 15 phút coi như lỗi (worker có thể đã chết giữa chừng), vẫn giữ nguyên
        // tiền ước tính đã giữ chỗ — không biết thật sự đã tốn bao nhiêu nên không tự ý trả lại.
        var staleCutoff = now - StaleAfter;
        await db.AiRuns.Where(x => x.Status == AiRunStatus.Running && x.CreatedAt < staleCutoff)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, AiRunStatus.Failed)
                .SetProperty(x => x.Error, "Việc treo quá 15 phút, coi như lỗi"), ct);

        var budget = await GetMonthlyBudgetAsync(ct);
        var monthStart = StartOfVnMonth(now);
        var spent = await db.AiRuns.Where(x => x.CreatedAt >= monthStart).SumAsync(x => x.CostUsd, ct);

        var pricing = options.Value.PricingFor(model);
        var estimate = await EstimateCostAsync(task, promptText, needsWeb, pricing, ct);

        // Hạn mức 0 luôn chặn, kể cả với model chưa rõ giá (ước tính 0 thì lẽ ra luôn lọt qua).
        if (budget <= 0 || spent + estimate > budget)
        {
            await tx.CommitAsync(ct);
            return null;
        }

        var run = new AiRun
        {
            Id = Guid.CreateVersion7(now), Task = task, Model = model, VideoId = videoId,
            Status = AiRunStatus.Running, CostUsd = estimate, CreatedAt = now,
        };
        db.AiRuns.Add(run);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return run;
    }

    /// <summary>Thay tiền ước tính bằng tiền thật khi có số token thật (xong hay lỗi mà Claude đã trả lời,
    /// ví dụ bị cắt vì dài quá). <paramref name="usage"/> null thì giữ nguyên tiền đã giữ chỗ lúc Reserve.</summary>
    public async Task FinishAsync(Guid runId, AiRunStatus status, ClaudeUsage? usage, string error, CancellationToken ct)
    {
        var run = await db.AiRuns.FirstAsync(x => x.Id == runId, ct);
        run.Status = status;
        run.Error = error;
        if (usage is not null)
        {
            run.InputTokens = usage.InputTokens;
            run.CacheWriteTokens = usage.CacheWriteTokens;
            run.CacheReadTokens = usage.CacheReadTokens;
            run.OutputTokens = usage.OutputTokens;
            run.WebSearches = usage.WebSearches;
            run.CostUsd = AiCost.Calculate(options.Value.PricingFor(run.Model), usage) ?? 0;
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Không gọi API, bạn tự dán câu trả lời — vẫn ghi lại một dòng cho đủ sổ, không qua hạn mức.</summary>
    public async Task RecordManualAsync(AiTask task, Guid? videoId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        db.AiRuns.Add(new AiRun
        {
            Id = Guid.CreateVersion7(now), Task = task, Model = "thu-cong", VideoId = videoId,
            Status = AiRunStatus.Done, CostUsd = 0, CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Chỉ đọc, không ghi gì — public để test đọc trước số tiền sẽ giữ chỗ, không phải đoán.</summary>
    public async Task<decimal> EstimateCostAsync(AiTask task, string promptText, bool needsWeb, ModelPricing? pricing, CancellationToken ct)
    {
        var estimatedInput = promptText.Length / 4; // ước lượng thô, khoảng 4 ký tự mỗi token
        // Lần dán tay (model "thu-cong") không gọi API nên không có số token thật, không tính vào trung bình.
        var recentOutputs = await db.AiRuns.AsNoTracking()
            .Where(x => x.Task == task && x.Status != AiRunStatus.Running && x.Model != "thu-cong")
            .OrderByDescending(x => x.CreatedAt).Take(10).Select(x => x.OutputTokens).ToListAsync(ct);
        // Chưa có lịch sử cùng loại việc thì lấy mức tối đa có thể, an toàn hơn là đoán thấp rồi vượt hạn mức.
        var estimatedOutput = recentOutputs.Count > 0 ? (long)recentOutputs.Average() : options.Value.MaxTokens;
        var estimatedSearches = needsWeb ? options.Value.MaxWebSearches : 0;
        return AiCost.Calculate(pricing, new ClaudeUsage(estimatedInput, 0, 0, estimatedOutput, estimatedSearches)) ?? 0;
    }

    public static DateTimeOffset StartOfVnMonth(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, RecurringScheduler.Zone);
        var firstOfMonth = new DateTime(local.Year, local.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        // Npgsql chỉ nhận DateTimeOffset có Offset=0 khi ghi vào timestamptz, nên luôn trả về giờ UTC.
        return new DateTimeOffset(firstOfMonth, RecurringScheduler.Zone.GetUtcOffset(firstOfMonth)).ToUniversalTime();
    }
}
