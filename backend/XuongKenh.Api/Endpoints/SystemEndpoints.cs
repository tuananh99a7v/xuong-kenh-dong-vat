using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Data;
using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Media;

namespace XuongKenh.Api.Endpoints;

public static class SystemEndpoints
{
    private static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(2);

    public static void MapSystem(this RouteGroupBuilder api)
    {
        api.MapGet("/system/status", async (AppDbContext db, IMediaStore store, IConfiguration config, IHostEnvironment env, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow();

            var byKind = await db.MediaAssets.AsNoTracking()
                .GroupBy(x => x.Kind)
                .Select(g => new MediaKindSizeDto(g.Key, g.Sum(x => x.Bytes)))
                .ToListAsync(ct);

            var stuckJobs = await db.Jobs.AsNoTracking()
                .CountAsync(x => x.Status == JobStatus.Queued && x.CreatedAt < now - StuckAfter, ct);

            long freeBytes;
            try
            {
                freeBytes = new DriveInfo(store.Root).AvailableFreeSpace;
            }
            catch (IOException)
            {
                freeBytes = -1;
            }

            var backup = LatestBackup(config, env);

            return new SystemStatusDto(freeBytes, byKind, backup, stuckJobs);
        }).RequireAuthorization("Owner");
    }

    private static BackupInfoDto? LatestBackup(IConfiguration config, IHostEnvironment env)
    {
        var configured = config["BackupRoot"];
        if (string.IsNullOrEmpty(configured)) return null;
        var root = Path.GetFullPath(configured, env.ContentRootPath);
        if (!Directory.Exists(root)) return null;

        var latest = new DirectoryInfo(root).GetFiles("*.dump")
            .OrderByDescending(x => x.LastWriteTimeUtc)
            .FirstOrDefault();
        return latest is null ? null : new BackupInfoDto(latest.LastWriteTimeUtc, latest.Length);
    }
}

public record MediaKindSizeDto(MediaKind Kind, long Bytes);
public record BackupInfoDto(DateTimeOffset At, long Bytes);
public record SystemStatusDto(long FreeBytes, List<MediaKindSizeDto> ByKind, BackupInfoDto? LastBackup, int StuckJobs);
