using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Jobs;
using XuongKenh.Api.Services.Security;

namespace XuongKenh.Api.Data;

/// <summary>Chạy migration và nạp dữ liệu mẫu còn thiếu.</summary>
public static class DbInitializer
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

        await db.Database.MigrateAsync(ct);

        var now = clock.GetUtcNow();
        var ideas = Read<Idea>("ideas.json");
        var knownIdeas = await db.Ideas.IgnoreQueryFilters().Select(x => x.Id).ToHashSetAsync(ct);
        var newIdeas = ideas.Where(x => !knownIdeas.Contains(x.Id)).ToList();
        foreach (var idea in newIdeas)
        {
            idea.Origin = IdeaOrigin.Seed;
            idea.IsChecked = true;
            idea.CreatedAt = now;
        }
        db.Ideas.AddRange(newIdeas);

        var scripts = Read<ScriptTemplate>("scripts.json");
        var knownScripts = await db.Scripts.IgnoreQueryFilters().Select(x => x.IdeaId).ToHashSetAsync(ct);
        for (var i = 0; i < scripts.Count; i++) scripts[i].SortOrder = i;
        var newScripts = scripts.Where(x => !knownScripts.Contains(x.IdeaId)).ToList();
        foreach (var scene in newScripts.SelectMany(x => x.Scenes)) scene.Id = Guid.CreateVersion7();
        db.Scripts.AddRange(newScripts);

        // Migration Species chạy trước khi có ý nào trên database mới tinh nên tự nó không tạo được loài
        // gì — làm lại đúng việc đó ở đây sau khi ý mẫu đã có, idempotent như các bước nạp mẫu khác ở trên.
        var newSpeciesCount = await LinkSpeciesAsync(db, now, ct);

        if (!await db.Channels.IgnoreQueryFilters().AnyAsync(ct)) db.Channels.Add(new Channel { Id = Guid.CreateVersion7(now), CreatedAt = now });

        if (!await db.RecurringJobs.AnyAsync(x => x.Type == "Cleanup", ct))
        {
            var time = new TimeOnly(3, 30);
            db.RecurringJobs.Add(new RecurringJob { Type = "Cleanup", TimeOfDay = time, NextRunAt = RecurringScheduler.NextRun(time, now) });
        }
        if (!await db.RecurringJobs.AnyAsync(x => x.Type == "RefreshTokens", ct))
        {
            var time = new TimeOnly(4, 0);
            db.RecurringJobs.Add(new RecurringJob { Type = "RefreshTokens", TimeOfDay = time, NextRunAt = RecurringScheduler.NextRun(time, now) });
        }
        if (!await db.RecurringJobs.AnyAsync(x => x.Type == "SyncMetrics", ct))
        {
            var time = new TimeOnly(5, 0);
            db.RecurringJobs.Add(new RecurringJob { Type = "SyncMetrics", TimeOfDay = time, NextRunAt = RecurringScheduler.NextRun(time, now) });
        }
        if (!await db.RecurringJobs.AnyAsync(x => x.Type == "WeeklyReport", ct))
        {
            var time = new TimeOnly(7, 0);
            db.RecurringJobs.Add(new RecurringJob { Type = "WeeklyReport", TimeOfDay = time, NextRunAt = RecurringScheduler.NextRun(time, now) });
        }
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Database sẵn sàng: thêm {Ideas} ý tưởng, {Scripts} kịch bản, {Species} loài",
            newIdeas.Count, newScripts.Count, newSpeciesCount);

        if (!await db.Users.AnyAsync(ct))
        {
            var code = scope.ServiceProvider.GetRequiredService<OwnerSetupCode>().Code;
            logger.LogWarning("=== Mã tạo chủ kênh: {Code} === (nhập mã này ở màn tạo chủ kênh lần đầu)", code);
        }
    }

    /// <summary>Tạo một loài cho mỗi tên khoa học khác nhau trong ideas, gắn vào ý và video tương ứng —
    /// hệt câu SQL của migration Species, nhưng chạy sau khi ý mẫu đã có trên database mới tinh. Đọc lại
    /// từ database (không tính trong bộ nhớ) nên phải lưu ý trước đó; idempotent qua ON CONFLICT DO NOTHING
    /// vì hàm này chạy lại mỗi lần khởi động app.</summary>
    private static async Task<int> LinkSpeciesAsync(AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        var before = await db.Species.CountAsync(ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO species (id, vi_name, english_name, scientific_name, created_at)
            SELECT gen_random_uuid(), min(animal), min(english_name), min(scientific_name), {now}
            FROM ideas WHERE scientific_name <> '' GROUP BY lower(scientific_name)
            ON CONFLICT ((lower(scientific_name))) DO NOTHING;
            """, ct);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE ideas i SET species_id = s.id FROM species s
            WHERE lower(s.scientific_name) = lower(i.scientific_name) AND i.species_id IS NULL;
            """, ct);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE videos v SET species_id = i.species_id FROM ideas i
            WHERE i.id = v.idea_id AND v.species_id IS NULL AND i.species_id IS NOT NULL;
            """, ct);
        return await db.Species.CountAsync(ct) - before;
    }

    private static List<T> Read<T>(string file)
    {
        var assembly = typeof(DbInitializer).Assembly;
        using var stream = assembly.GetManifestResourceStream($"XuongKenh.Api.Seed.{file}")
            ?? throw new InvalidOperationException($"Thiếu tệp dữ liệu mẫu {file}");
        return JsonSerializer.Deserialize<List<T>>(stream, Json) ?? [];
    }
}
