using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Services.Reports;

namespace XuongKenh.Api.Endpoints;

/// <summary>Báo cáo tuần (prompt 20): bản so cùng tuổi tính ngay lúc hỏi (<see cref="ReportService"/>),
/// và báo cáo tuần trước đã tính sẵn bằng SQL mỗi đêm (<see cref="Jobs.WeeklyReportHandler"/>).</summary>
public static class ReportsEndpoints
{
    private const int DefaultAgeHours = 168; // 7 ngày, đúng docs/05 mục 7 "so nhóm và kiểu ở tuổi 7 ngày"
    private const int RecentWeeks = 8;

    public static void MapReports(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/reports");

        group.MapGet("/summary", async (Guid channelId, int? ageHours, ReportService reports, CancellationToken ct) =>
            await reports.SummaryAsync(channelId, ageHours ?? DefaultAgeHours, ct));

        group.MapGet("/weekly", async (Guid channelId, AppDbContext db, CancellationToken ct) =>
        {
            var reports = await db.WeeklyReports.AsNoTracking().Where(x => x.ChannelId == channelId)
                .OrderByDescending(x => x.WeekStart).Take(RecentWeeks).ToListAsync(ct);
            return reports.Select(WeeklyReportDto.From);
        });

        group.MapPost("/weekly/{id:guid}/lessons", async Task<Results<Ok<WeeklyReportDto>, NotFound>> (
            Guid id, SaveLessonsRequest request, AppDbContext db, CancellationToken ct) =>
        {
            var report = await db.WeeklyReports.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (report is null) return TypedResults.NotFound();
            report.Lessons = string.Join('\n', request.Lessons.Select(x => x.Trim()).Where(x => x.Length > 0).Take(3));
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(WeeklyReportDto.From(report));
        });
    }
}
