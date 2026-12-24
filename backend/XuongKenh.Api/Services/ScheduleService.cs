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
        var taken = await db.Videos.Where(x => x.PublishDate != null).Select(x => x.PublishDate!.Value).ToHashSetAsync(ct);
        using var dates = FreeDates(request.From, [.. channel.PostDays], taken).GetEnumerator();
        DateOnly? Next() => dates.MoveNext() ? dates.Current : null;

        var undated = await db.Videos
            .Where(x => x.ChannelId == request.ChannelId && x.PublishDate == null && x.Stage != VideoStage.Posted)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .ToListAsync(ct);
        foreach (var video in undated)
        {
            video.PublishDate = Next();
            video.UpdatedAt = clock.GetUtcNow();
        }

        List<Video> created = [];
        if (request.IncludeScripts)
        {
            var scripts = await UnusedScripts().ToListAsync(ct);
            created.AddRange(scripts.Select(x => factory.FromScript(x, request.ChannelId, Next())));
            db.Videos.AddRange(created);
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
