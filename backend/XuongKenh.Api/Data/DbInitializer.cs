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
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Database sẵn sàng: thêm {Ideas} ý tưởng, {Scripts} kịch bản", newIdeas.Count, newScripts.Count);

        if (!await db.Users.AnyAsync(ct))
        {
            var code = scope.ServiceProvider.GetRequiredService<OwnerSetupCode>().Code;
            logger.LogWarning("=== Mã tạo chủ kênh: {Code} === (nhập mã này ở màn tạo chủ kênh lần đầu)", code);
        }
    }

    private static List<T> Read<T>(string file)
    {
        var assembly = typeof(DbInitializer).Assembly;
        using var stream = assembly.GetManifestResourceStream($"XuongKenh.Api.Seed.{file}")
            ?? throw new InvalidOperationException($"Thiếu tệp dữ liệu mẫu {file}");
        return JsonSerializer.Deserialize<List<T>>(stream, Json) ?? [];
    }
}
