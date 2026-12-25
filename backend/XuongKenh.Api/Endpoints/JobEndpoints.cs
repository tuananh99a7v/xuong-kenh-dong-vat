using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;

namespace XuongKenh.Api.Endpoints;

public static class JobEndpoints
{
    public static void MapJobs(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/jobs");

        group.MapGet("/", async (Guid? videoId, bool? active, AppDbContext db, CancellationToken ct) =>
        {
            var query = db.Jobs.AsNoTracking().AsQueryable();
            if (videoId is { } v) query = query.Where(x => x.VideoId == v);
            if (active == true) query = query.Where(x => x.Status == JobStatus.Queued || x.Status == JobStatus.Running);
            var jobs = await query.OrderByDescending(x => x.CreatedAt).Take(50).ToListAsync(ct);
            return jobs.Select(JobDto.From);
        });

        group.MapGet("/{id:guid}", async Task<Results<Ok<JobDto>, NotFound>> (Guid id, AppDbContext db, CancellationToken ct) =>
            await db.Jobs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) is { } job
                ? TypedResults.Ok(JobDto.From(job))
                : TypedResults.NotFound());

        group.MapPost("/{id:guid}/cancel", async Task<Results<NoContent, NotFound, ProblemHttpResult>> (Guid id, AppDbContext db, JobQueue queue, CancellationToken ct) =>
        {
            if (await IsPublicationJobAsync(db, id, ct)) return PublicationJobRejected();
            return await queue.RequestCancelAsync(id, ct) is not null ? TypedResults.NoContent() : TypedResults.NotFound();
        });

        group.MapPost("/{id:guid}/retry", async Task<Results<Ok<JobDto>, NotFound, Conflict, ProblemHttpResult>> (Guid id, AppDbContext db, JobQueue queue, CancellationToken ct) =>
        {
            if (await IsPublicationJobAsync(db, id, ct)) return PublicationJobRejected();
            try
            {
                return await queue.RetryAsync(id, ct) is { } job ? TypedResults.Ok(JobDto.From(job)) : TypedResults.NotFound();
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return TypedResults.Conflict();
            }
        });

        // Không truyền eventType ở đây: mỗi SseItem đã tự mang tên sự kiện riêng, truyền thêm sẽ
        // bị trình biên dịch chọn nhầm sang overload ServerSentEvents<T>(IAsyncEnumerable<T>, string).
        group.MapGet("/events", (AppDbContext db, CancellationToken ct) => TypedResults.ServerSentEvents(StreamAsync(db, ct)));
    }

    /// <summary>Đọc bảng jobs mỗi giây, chỉ gửi việc nào vừa đổi so với lần trước.</summary>
    private static async IAsyncEnumerable<SseItem<JobDto>> StreamAsync(AppDbContext db, [EnumeratorCancellation] CancellationToken ct)
    {
        Dictionary<Guid, (JobStatus Status, int Progress, string Message)> seen = [];
        while (!ct.IsCancellationRequested)
        {
            var since = DateTimeOffset.UtcNow.AddMinutes(-1);
            var jobs = await db.Jobs.AsNoTracking()
                .Where(x => x.Status == JobStatus.Queued || x.Status == JobStatus.Running || x.FinishedAt > since)
                .ToListAsync(ct);
            foreach (var job in jobs)
            {
                var snapshot = (job.Status, job.Progress, job.Message);
                if (seen.TryGetValue(job.Id, out var before) && before == snapshot) continue;
                seen[job.Id] = snapshot;
                yield return new SseItem<JobDto>(JobDto.From(job), "job");
            }
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }

    /// <summary>Việc đăng (PublishYouTube, PublishTikTok, CheckPublication) chỉ hủy/đăng lại qua
    /// /api/publications, không qua đường này — nếu không, người phụ có thể vượt qua ux_publications_active
    /// (docs/14 mục 8).</summary>
    private static async Task<bool> IsPublicationJobAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        await db.Jobs.AsNoTracking().Where(x => x.Id == id).Select(x => x.Type).FirstOrDefaultAsync(ct) is { } type
        && PublicationsEndpoints.PublicationJobTypes.Contains(type);

    private static ProblemHttpResult PublicationJobRejected() =>
        TypedResults.Problem("Việc đăng chỉ hủy hoặc đăng lại được từ màn Đăng", statusCode: StatusCodes.Status422UnprocessableEntity);
}
