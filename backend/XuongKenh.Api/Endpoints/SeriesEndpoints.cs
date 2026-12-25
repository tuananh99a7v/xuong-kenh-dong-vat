using System.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Endpoints;

/// <summary>Loạt video có khuôn chung (prompt 21): câu mở/câu kết quen thuộc, đánh số tập tự tăng.</summary>
public static class SeriesEndpoints
{
    public static void MapSeries(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/series");

        group.MapGet("/", async (Guid channelId, AppDbContext db, CancellationToken ct) =>
            await db.Series.AsNoTracking().Where(x => x.ChannelId == channelId)
                .OrderBy(x => x.Name).Select(x => SeriesDto.From(x)).ToListAsync(ct));

        group.MapPost("/", async (SeriesRequest request, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow();
            var series = new Series
            {
                Id = Guid.CreateVersion7(now), ChannelId = request.ChannelId, Name = request.Name.Trim(),
                Description = request.Description, Format = request.Format, Opening = request.Opening.Trim(),
                Closing = request.Closing.Trim(), CreatedAt = now,
            };
            db.Series.Add(series);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"/api/series/{series.Id}", SeriesDto.From(series));
        });

        group.MapPut("/{id:guid}", async Task<Results<Ok<SeriesDto>, NotFound>> (Guid id, SeriesRequest request, AppDbContext db, CancellationToken ct) =>
        {
            var series = await db.Series.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (series is null) return TypedResults.NotFound();

            // Sửa loạt không đổi video đã có — Opening/Closing/Format chỉ ảnh hưởng tập viết SAU lần sửa này.
            series.Name = request.Name.Trim();
            series.Description = request.Description;
            series.Format = request.Format;
            series.Opening = request.Opening.Trim();
            series.Closing = request.Closing.Trim();
            await db.SaveChangesAsync(ct);
            return TypedResults.Ok(SeriesDto.From(series));
        });

        group.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (Guid id, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var count = await db.Series.Where(x => x.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ArchivedAt, clock.GetUtcNow()), ct);
            return count == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
        });
    }

    /// <summary>Lấy số tập kế tiếp và tăng `next_episode` trong cùng một câu lệnh — nhiều yêu cầu tạo tập
    /// cùng lúc vẫn ra số khác nhau, liền nhau, vì PostgreSQL tự khóa đúng dòng đang `UPDATE` (tự kiểm mục 1).
    /// Không tính từ số tập lớn nhất đang có vì tập đã xóa bị ẩn khỏi mọi truy vấn thường (mục 2/3).</summary>
    public static async Task<int?> NextEpisodeAsync(AppDbContext db, Guid seriesId, CancellationToken ct)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open) await db.Database.OpenConnectionAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE series SET next_episode = next_episode + 1 WHERE id = @id AND archived_at IS NULL RETURNING next_episode - 1";
        command.Parameters.Add(new NpgsqlParameter("id", seriesId));
        if (db.Database.CurrentTransaction is { } transaction) command.Transaction = (NpgsqlTransaction)transaction.GetDbTransaction();

        var result = await command.ExecuteScalarAsync(ct);
        return result is int episodeNo ? episodeNo : null;
    }
}
