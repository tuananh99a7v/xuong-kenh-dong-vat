using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Endpoints;

namespace XuongKenh.Api.Services;

/// <summary>Xếp ngày đăng cho video chưa có ngày, rồi tới các kịch bản viết sẵn chưa dùng.</summary>
public class ScheduleService(AppDbContext db, VideoFactory factory, TimeProvider clock)
{
    public async Task<ScheduleResult> FillAsync(ScheduleRequest request, CancellationToken ct)
    {
        var channel = await db.Channels.AsNoTracking().SingleAsync(x => x.Id == request.ChannelId, ct);
        // Chỉ tính trong đúng kênh này — lịch kênh khác không được chiếm hay chặn ngày của kênh này (tự kiểm mục 2).
        var taken = await db.Videos.AsNoTracking()
            .Where(x => x.ChannelId == request.ChannelId && x.PublishDate != null)
            .Select(x => new { PublishDate = x.PublishDate!.Value, x.SeriesId })
            .ToListAsync(ct);
        var takenDates = taken.Select(x => x.PublishDate).ToHashSet();
        using var dates = FreeDates(request.From, [.. channel.PostDays], takenDates).GetEnumerator();
        DateOnly? Next() => dates.MoveNext() ? dates.Current : null;

        var undated = await db.Videos
            .Where(x => x.ChannelId == request.ChannelId && x.PublishDate == null && x.Stage != VideoStage.Posted)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .ToListAsync(ct);

        List<Video> created = [];
        if (request.IncludeScripts)
        {
            var scripts = await UnusedScripts().ToListAsync(ct);
            created.AddRange(scripts.Select(x => factory.FromScript(x, request.ChannelId)));
            db.Videos.AddRange(created);
        }

        // Ngày đăng gần nhất đã có (nếu có) quyết định loạt nào KHÔNG được xếp tiếp ngay sau — kịch bản viết
        // sẵn luôn không thuộc loạt nào nên tự nhiên làm được chỗ đệm giữa hai tập cùng loạt (mục 4).
        Guid? lastSeriesId = taken.Count == 0 ? null : taken.OrderByDescending(x => x.PublishDate).First().SeriesId;
        var remaining = new List<Video>(undated.Count + created.Count);
        remaining.AddRange(undated);
        remaining.AddRange(created);
        while (remaining.Count > 0)
        {
            var date = Next();
            if (date is null) break; // hết ngày trống trong phạm vi tính (tự kiểm FreeDates, hiếm khi xảy ra)

            var pick = remaining.FirstOrDefault(v => v.SeriesId is null || v.SeriesId != lastSeriesId) ?? remaining[0];
            pick.PublishDate = date;
            pick.UpdatedAt = clock.GetUtcNow();
            lastSeriesId = pick.SeriesId;
            remaining.Remove(pick);
        }

        await db.SaveChangesAsync(ct);
        return new ScheduleResult([.. created.Select(x => x.Id)], [.. undated.Select(x => x.Id)]);
    }

    /// <summary>Trả lại như trước khi xếp: bỏ video vừa thêm, xóa ngày vừa gán.</summary>
    public async Task UndoAsync(ScheduleResult result, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Videos.Where(x => result.Created.Contains(x.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.DeletedAt, now), ct);
        await db.Videos.Where(x => result.Scheduled.Contains(x.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.PublishDate, (DateOnly?)null).SetProperty(x => x.UpdatedAt, now), ct);
        await transaction.CommitAsync(ct);
    }

    public IQueryable<ScriptTemplate> UnusedScripts() =>
        db.Scripts.AsNoTracking().Include(x => x.Idea)
            .Where(x => !db.Videos.Any(v => v.IdeaId == x.IdeaId))
            .OrderBy(x => x.SortOrder);

    /// <summary>Các ngày trống rơi vào thứ đã chọn, tính tối đa hơn hai năm.</summary>
    public static IEnumerable<DateOnly> FreeDates(DateOnly from, HashSet<int> weekdays, HashSet<DateOnly> taken)
    {
        for (var n = 0; n < 800; n++)
        {
            var day = from.AddDays(n);
            if (weekdays.Contains((int)day.DayOfWeek) && !taken.Contains(day)) yield return day;
        }
    }
}
