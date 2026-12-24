using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Jobs;

/// <summary>Hàng đợi việc nền. Chín câu lệnh nguyên văn theo docs/ma-mau/HangDoi.sql, chạy qua Npgsql
/// trong cùng kết nối và giao dịch của AppDbContext.</summary>
public class JobQueue(AppDbContext db, TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Trùng dedupeKey với một việc đang chờ hoặc đang chạy thì trả về việc đó, không tạo thêm.</summary>
    public async Task<Job> EnqueueAsync(string type, object payload, Guid? videoId = null, string? dedupeKey = null,
        DateTimeOffset? runAt = null, int priority = 0, int maxAttempts = 3, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        await using (var command = await CommandAsync("""
            INSERT INTO jobs (id, type, status, payload, video_id, dedupe_key, priority, attempts, max_attempts, run_at, created_at,
                progress, message, error, cancel_requested)
            VALUES (@id, @type, 'Queued', @payload::jsonb, @videoId, @dedupeKey, @priority, 0, @maxAttempts, @runAt, @now,
                0, '', '', false)
            ON CONFLICT (dedupe_key) WHERE status IN ('Queued', 'Running') DO NOTHING
            RETURNING *;
            """, ct))
        {
            command.Parameters.AddWithValue("id", Guid.CreateVersion7(now));
            command.Parameters.AddWithValue("type", type);
            command.Parameters.AddWithValue("payload", JsonSerializer.Serialize(payload, Json));
            command.Parameters.AddWithValue("videoId", (object?)videoId ?? DBNull.Value);
            command.Parameters.AddWithValue("dedupeKey", (object?)dedupeKey ?? DBNull.Value);
            command.Parameters.AddWithValue("priority", priority);
            command.Parameters.AddWithValue("maxAttempts", maxAttempts);
            command.Parameters.AddWithValue("runAt", runAt ?? now);
            command.Parameters.AddWithValue("now", now);

            await using var reader = await command.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct)) return Read(reader);
        }

        await using var existing = await CommandAsync(
            "SELECT * FROM jobs WHERE dedupe_key = @dedupeKey AND status IN ('Queued', 'Running') LIMIT 1;", ct);
        existing.Parameters.AddWithValue("dedupeKey", dedupeKey!);
        await using var existingReader = await existing.ExecuteReaderAsync(ct);
        await existingReader.ReadAsync(ct);
        return Read(existingReader);
    }

    /// <summary>Lấy một việc loại worker này biết làm. Việc đang chạy mà quá hạn khóa nghĩa là worker đã chết.</summary>
    public async Task<Job?> ClaimAsync(string[] types, string worker, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET
                status = 'Running', attempts = attempts + 1, locked_by = @worker,
                locked_until = now() + interval '2 minutes', started_at = coalesce(started_at, now())
            WHERE id = (
                SELECT id FROM jobs
                WHERE type = ANY (@types)
                  AND (status = 'Queued' AND run_at <= now() OR status = 'Running' AND locked_until < now())
                  AND attempts < max_attempts AND NOT cancel_requested
                ORDER BY priority DESC, run_at
                FOR UPDATE SKIP LOCKED
                LIMIT 1)
            RETURNING *;
            """, ct);
        command.Parameters.AddWithValue("types", types);
        command.Parameters.AddWithValue("worker", worker);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    /// <summary>Không trả về gì nghĩa là việc đã bị worker khác lấy: dừng ngay, bỏ kết quả.</summary>
    public async Task<bool?> HeartbeatAsync(Guid id, string worker, int progress, string message, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET locked_until = now() + interval '2 minutes', progress = @progress, message = @message
            WHERE id = @id AND locked_by = @worker AND status = 'Running'
            RETURNING cancel_requested;
            """, ct);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("worker", worker);
        command.Parameters.AddWithValue("progress", progress);
        command.Parameters.AddWithValue("message", message);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? reader.GetBoolean(0) : null;
    }

    public async Task CompleteAsync(Guid id, string worker, object? result, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET status = 'Done', progress = 100, result = @result::jsonb, finished_at = now(), locked_by = NULL, locked_until = NULL
            WHERE id = @id AND locked_by = @worker AND status = 'Running';
            """, ct);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("worker", worker);
        command.Parameters.AddWithValue("result", (object?)(result is null ? null : JsonSerializer.Serialize(result, Json)) ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Lỗi tạm thời thì xếp lại, chờ lâu dần; lỗi hẳn hoặc hết lượt thì dừng. Trả về trạng thái sau cùng.</summary>
    public async Task<JobStatus> FailAsync(Guid id, string worker, bool retry, string error, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET
                status = CASE WHEN @retry AND attempts < max_attempts THEN 'Queued' ELSE 'Failed' END,
                run_at = now() + interval '30 seconds' * power(4, attempts - 1),
                finished_at = CASE WHEN @retry AND attempts < max_attempts THEN NULL ELSE now() END,
                error = @error, locked_by = NULL, locked_until = NULL
            WHERE id = @id AND locked_by = @worker AND status = 'Running'
            RETURNING status;
            """, ct);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("worker", worker);
        command.Parameters.AddWithValue("retry", retry);
        command.Parameters.AddWithValue("error", error);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Enum.Parse<JobStatus>(reader.GetString(0)) : JobStatus.Failed;
    }

    /// <summary>Dọn việc mà worker chết ở lượt cuối hoặc chết sau khi bấm Hủy. Gọi mỗi phút.</summary>
    public async Task<List<Job>> ReapDeadAsync(CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET
                status = CASE WHEN cancel_requested THEN 'Canceled' ELSE 'Failed' END,
                error = CASE WHEN cancel_requested THEN '' ELSE 'Máy dừng giữa chừng quá nhiều lần' END,
                finished_at = now(), locked_by = NULL, locked_until = NULL
            WHERE status = 'Running' AND locked_until < now() AND (attempts >= max_attempts OR cancel_requested)
            RETURNING *;
            """, ct);
        await using var reader = await command.ExecuteReaderAsync(ct);
        List<Job> jobs = [];
        while (await reader.ReadAsync(ct)) jobs.Add(Read(reader));
        return jobs;
    }

    /// <summary>Việc còn chờ thì hủy ngay, việc đang chạy thì đánh dấu để worker tự dừng.</summary>
    public async Task<Job?> RequestCancelAsync(Guid id, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET
                cancel_requested = true,
                status = CASE WHEN status = 'Queued' THEN 'Canceled' ELSE status END,
                finished_at = CASE WHEN status = 'Queued' THEN now() ELSE finished_at END
            WHERE id = @id AND status IN ('Queued', 'Running')
            RETURNING *;
            """, ct);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    /// <summary>Worker đã dừng theo lệnh Hủy.</summary>
    public async Task MarkCanceledAsync(Guid id, string worker, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET status = 'Canceled', finished_at = now(), locked_by = NULL, locked_until = NULL
            WHERE id = @id AND locked_by = @worker AND status = 'Running';
            """, ct);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("worker", worker);
        await command.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Đã có việc cùng dedupe_key đang chờ thì ux_jobs_dedupe báo lỗi 23505, bắt ở nơi gọi và trả 409.</summary>
    public async Task<Job?> RetryAsync(Guid id, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET
                status = 'Queued', attempts = 0, cancel_requested = false, progress = 0, message = '', error = '',
                run_at = now(), started_at = NULL, finished_at = NULL
            WHERE id = @id AND status IN ('Failed', 'Canceled')
            RETURNING *;
            """, ct);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    /// <summary>Ứng dụng tắt bình thường: trả việc lại, không tính lượt này.</summary>
    public async Task ReleaseAsync(Guid id, string worker, CancellationToken ct)
    {
        await using var command = await CommandAsync("""
            UPDATE jobs SET status = 'Queued', attempts = attempts - 1, run_at = now(), locked_by = NULL, locked_until = NULL
            WHERE id = @id AND locked_by = @worker AND status = 'Running';
            """, ct);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("worker", worker);
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<NpgsqlCommand> CommandAsync(string sql, CancellationToken ct)
    {
        if (db.Database.GetDbConnection().State != ConnectionState.Open) await db.Database.OpenConnectionAsync(ct);
        var command = new NpgsqlCommand(sql, (NpgsqlConnection)db.Database.GetDbConnection());
        if (db.Database.CurrentTransaction is { } transaction) command.Transaction = (NpgsqlTransaction)transaction.GetDbTransaction();
        return command;
    }

    private static Job Read(NpgsqlDataReader r) => new()
    {
        Id = r.GetGuid(r.GetOrdinal("id")),
        Type = r.GetString(r.GetOrdinal("type")),
        Status = Enum.Parse<JobStatus>(r.GetString(r.GetOrdinal("status"))),
        Payload = r.GetString(r.GetOrdinal("payload")),
        Result = r.IsDBNull(r.GetOrdinal("result")) ? null : r.GetString(r.GetOrdinal("result")),
        VideoId = r.IsDBNull(r.GetOrdinal("video_id")) ? null : r.GetGuid(r.GetOrdinal("video_id")),
        DedupeKey = r.IsDBNull(r.GetOrdinal("dedupe_key")) ? null : r.GetString(r.GetOrdinal("dedupe_key")),
        Priority = r.GetInt32(r.GetOrdinal("priority")),
        Attempts = r.GetInt32(r.GetOrdinal("attempts")),
        MaxAttempts = r.GetInt32(r.GetOrdinal("max_attempts")),
        RunAt = r.GetFieldValue<DateTimeOffset>(r.GetOrdinal("run_at")),
        Progress = r.GetInt32(r.GetOrdinal("progress")),
        Message = r.GetString(r.GetOrdinal("message")),
        Error = r.GetString(r.GetOrdinal("error")),
        CancelRequested = r.GetBoolean(r.GetOrdinal("cancel_requested")),
        LockedBy = r.IsDBNull(r.GetOrdinal("locked_by")) ? null : r.GetString(r.GetOrdinal("locked_by")),
        LockedUntil = r.IsDBNull(r.GetOrdinal("locked_until")) ? null : r.GetFieldValue<DateTimeOffset>(r.GetOrdinal("locked_until")),
        CreatedAt = r.GetFieldValue<DateTimeOffset>(r.GetOrdinal("created_at")),
        StartedAt = r.IsDBNull(r.GetOrdinal("started_at")) ? null : r.GetFieldValue<DateTimeOffset>(r.GetOrdinal("started_at")),
        FinishedAt = r.IsDBNull(r.GetOrdinal("finished_at")) ? null : r.GetFieldValue<DateTimeOffset>(r.GetOrdinal("finished_at")),
    };
}
