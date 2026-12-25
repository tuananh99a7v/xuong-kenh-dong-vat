using Microsoft.EntityFrameworkCore;
using XuongKenh.Api.Domain;

namespace XuongKenh.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Idea> Ideas => Set<Idea>();
    public DbSet<ScriptTemplate> Scripts => Set<ScriptTemplate>();
    public DbSet<Video> Videos => Set<Video>();
    public DbSet<VideoPost> VideoPosts => Set<VideoPost>();
    public DbSet<Channel> Channels => Set<Channel>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<RecurringJob> RecurringJobs => Set<RecurringJob>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<VoiceTake> VoiceTakes => Set<VoiceTake>();
    public DbSet<SceneClip> SceneClips => Set<SceneClip>();
    public DbSet<EditSettings> EditSettings => Set<EditSettings>();
    public DbSet<Render> Renders => Set<Render>();
    public DbSet<FootageSearch> FootageSearches => Set<FootageSearch>();
    public DbSet<TtsUsage> TtsUsages => Set<TtsUsage>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<ConnectedAccount> ConnectedAccounts => Set<ConnectedAccount>();
    public DbSet<Publication> Publications => Set<Publication>();
    public DbSet<Species> Species => Set<Species>();
    public DbSet<AiRun> AiRuns => Set<AiRun>();
    public DbSet<NarrationClaim> Claims => Set<NarrationClaim>();
    public DbSet<SourcePage> SourcePages => Set<SourcePage>();
    public DbSet<MetricSnapshot> MetricSnapshots => Set<MetricSnapshot>();
    public DbSet<RetentionCurve> RetentionCurves => Set<RetentionCurve>();
    public DbSet<WeeklyReport> WeeklyReports => Set<WeeklyReport>();
    public DbSet<Series> Series => Set<Series>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Idea>(e =>
        {
            e.ToTable("ideas");
            e.HasQueryFilter(x => x.DeletedAt == null);
            e.Property(x => x.Id).HasMaxLength(60);
            e.Property(x => x.Group).HasMaxLength(20);
            e.Property(x => x.Format).HasMaxLength(20);
            e.Property(x => x.Animal).HasMaxLength(120);
            e.Property(x => x.EnglishName).HasMaxLength(120);
            e.Property(x => x.ScientificName).HasMaxLength(120);
            e.Property(x => x.Hook).HasMaxLength(300);
            e.Property(x => x.Origin).HasConversion<string>().HasMaxLength(10);
            e.ComplexCollection(x => x.Sources, c => c.ToJson());
            e.HasOne<Species>().WithMany().HasForeignKey(x => x.SpeciesId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.Group);
            e.HasIndex(x => x.SpeciesId);
        });

        model.Entity<ScriptTemplate>(e =>
        {
            e.ToTable("script_templates");
            e.HasKey(x => x.IdeaId);
            e.HasOne(x => x.Idea).WithOne().HasForeignKey<ScriptTemplate>(x => x.IdeaId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.Idea.DeletedAt == null);
            e.Property(x => x.Title).HasMaxLength(200);
            e.ComplexCollection(x => x.Scenes, c => c.ToJson());
        });

        model.Entity<Video>(e =>
        {
            e.ToTable("videos", t => t.HasCheckConstraint("ck_videos_episode_no", "episode_no > 0"));
            e.HasQueryFilter(x => x.DeletedAt == null);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Group).HasMaxLength(20);
            e.Property(x => x.Format).HasMaxLength(20);
            e.Property(x => x.Stage).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.HookType).HasMaxLength(20);
            e.Property(x => x.Version).IsRowVersion();
            e.ComplexCollection(x => x.Scenes, c => c.ToJson());
            e.ComplexCollection(x => x.Sources, c => c.ToJson());
            e.ComplexCollection(x => x.Credits, c => c.ToJson());
            e.HasOne(x => x.Idea).WithMany().HasForeignKey(x => x.IdeaId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Channel>().WithMany().HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Species>().WithMany().HasForeignKey(x => x.SpeciesId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Series>().WithMany().HasForeignKey(x => x.SeriesId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Posts).WithOne().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.PublishDate);
            e.HasIndex(x => x.ChannelId);
            e.HasIndex(x => x.SpeciesId);
            e.HasIndex(x => new { x.SeriesId, x.EpisodeNo }).IsUnique()
                .HasDatabaseName("ux_videos_episode")
                .HasFilter("series_id IS NOT NULL AND deleted_at IS NULL");
        });

        model.Entity<VideoPost>(e =>
        {
            e.ToTable("video_posts");
            e.HasKey(x => new { x.VideoId, x.Platform });
            e.Property(x => x.Platform).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Url).HasMaxLength(500);
            e.Property(x => x.ExternalId).HasMaxLength(120);
            e.Ignore(x => x.IsEmpty);
        });

        model.Entity<Channel>(e =>
        {
            e.ToTable("channels", t => t.HasCheckConstraint("ck_channels_tts_rate", "tts_rate BETWEEN 0.5 AND 2"));
            e.HasQueryFilter(x => x.ArchivedAt == null);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(60);
            e.Property(x => x.TtsVoice).HasMaxLength(80);
            e.Property(x => x.TtsRate).HasDefaultValue(1);
        });

        model.Entity<TtsUsage>(e =>
        {
            e.ToTable("tts_usage");
            e.HasKey(x => new { x.Provider, x.Month });
            e.Property(x => x.Provider).HasMaxLength(20);
        });

        model.Entity<Job>(e =>
        {
            e.ToTable("jobs", t => t.HasCheckConstraint("ck_jobs_progress", "progress BETWEEN 0 AND 100"));
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasMaxLength(40);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Payload).HasColumnType("jsonb");
            e.Property(x => x.Result).HasColumnType("jsonb");
            e.Property(x => x.DedupeKey).HasMaxLength(200);
            e.Property(x => x.Message).HasMaxLength(200);
            e.Property(x => x.LockedBy).HasMaxLength(80);
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.Priority, x.RunAt }).IsDescending(true, false).HasFilter("status = 'Queued'").HasDatabaseName("ix_jobs_waiting");
            e.HasIndex(x => x.LockedUntil).HasFilter("status = 'Running'").HasDatabaseName("ix_jobs_running");
            e.HasIndex(x => x.VideoId);
            e.HasIndex(x => x.DedupeKey).IsUnique().HasFilter("status IN ('Queued', 'Running')").HasDatabaseName("ux_jobs_dedupe");
        });

        model.Entity<RecurringJob>(e =>
        {
            e.ToTable("recurring_jobs");
            e.HasKey(x => x.Type);
            e.Property(x => x.Type).HasMaxLength(40).ValueGeneratedNever();
        });

        model.Entity<MediaAsset>(e =>
        {
            e.ToTable("media_assets");
            e.HasQueryFilter(x => x.DeletedAt == null);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Origin).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.FilePath).HasMaxLength(300);
            e.Property(x => x.PreviewPath).HasMaxLength(300);
            e.Property(x => x.ThumbPath).HasMaxLength(300);
            e.Property(x => x.ContentType).HasMaxLength(100);
            e.Property(x => x.Sha256).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.Author).HasMaxLength(200);
            e.Property(x => x.AuthorUrl).HasMaxLength(500);
            e.Property(x => x.License).HasMaxLength(60);
            e.Property(x => x.LicenseUrl).HasMaxLength(500);
            e.Property(x => x.SourceUrl).HasMaxLength(500);
            e.Property(x => x.ExternalId).HasMaxLength(120);
            e.HasIndex(x => new { x.Kind, x.CreatedAt }).IsDescending(false, true);
            e.HasIndex(x => new { x.Origin, x.ExternalId }).IsUnique().HasFilter("external_id IS NOT NULL AND deleted_at IS NULL").HasDatabaseName("ux_media_external");
        });

        model.Entity<VoiceTake>(e =>
        {
            e.ToTable("voice_takes");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.NarrationHash).HasMaxLength(64).IsFixedLength();
            e.Property(x => x.VoiceName).HasMaxLength(80);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            // Hai chỉ mục khác nhau trên cùng cột nên phải đặt tên ngay trong HasIndex, không thì EF gộp làm một.
            e.HasIndex(x => new { x.VideoId, x.SceneId }, "ix_voice_takes_video_id_scene_id");
            e.HasIndex(x => x.AssetId);
            e.HasIndex(x => new { x.VideoId, x.SceneId }, "ux_voice_selected").IsUnique().HasFilter("is_selected");
        });

        model.Entity<SceneClip>(e =>
        {
            e.ToTable("scene_clips", t =>
            {
                t.HasCheckConstraint("ck_scene_clips_in_ms", "in_ms >= 0");
                t.HasCheckConstraint("ck_scene_clips_duration_ms", "duration_ms > 0");
                t.HasCheckConstraint("ck_scene_clips_focus_x", "focus_x BETWEEN 0 AND 1");
            });
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Fit).HasConversion<string>().HasMaxLength(10);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.VideoId, x.SceneId, x.SortOrder });
            e.HasIndex(x => x.AssetId);
        });

        model.Entity<EditSettings>(e =>
        {
            e.ToTable("edit_settings", t =>
            {
                t.HasCheckConstraint("ck_edit_settings_pause_ms", "pause_ms BETWEEN 0 AND 3000");
                t.HasCheckConstraint("ck_edit_settings_music_db", "music_db BETWEEN -40 AND 0");
            });
            e.HasKey(x => x.VideoId);
            e.Property(x => x.VideoId).ValueGeneratedNever();
            e.HasOne<Video>().WithOne().HasForeignKey<EditSettings>(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<MediaAsset>().WithMany().HasForeignKey(x => x.MusicAssetId).OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<Render>(e =>
        {
            e.ToTable("renders");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Profile).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.InputHash).HasMaxLength(64).IsFixedLength();
            e.ComplexCollection(x => x.Scenes, c => c.ToJson());
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.VideoId, x.CreatedAt }).IsDescending(false, true);
        });

        model.Entity<FootageSearch>(e =>
        {
            e.ToTable("footage_searches");
            e.HasKey(x => x.CacheKey);
            e.Property(x => x.CacheKey).HasMaxLength(64).IsFixedLength().ValueGeneratedNever();
            e.Property(x => x.Response).HasColumnType("jsonb");
        });

        model.Entity<User>(e =>
        {
            e.ToTable("users");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Username).HasMaxLength(40);
            e.Property(x => x.DisplayName).HasMaxLength(80);
            e.Property(x => x.PasswordHash).HasMaxLength(300);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => x.Username).IsUnique();
        });

        model.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_log");
            e.Property(x => x.Id).ValueGeneratedOnAdd().UseIdentityAlwaysColumn();
            e.Property(x => x.Action).HasMaxLength(40);
            e.Property(x => x.Target).HasMaxLength(120);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.CreatedAt).IsDescending();
        });

        model.Entity<AppSetting>(e =>
        {
            e.ToTable("app_settings");
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(60).ValueGeneratedNever();
            e.Property(x => x.Value).HasColumnType("jsonb");
        });

        model.Entity<ConnectedAccount>(e =>
        {
            e.ToTable("connected_accounts");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Platform).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.ExternalId).HasMaxLength(120);
            e.Property(x => x.DisplayName).HasMaxLength(200);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.HasOne<Channel>().WithMany().HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ChannelId, x.Platform }).IsUnique();
        });

        model.Entity<Publication>(e =>
        {
            e.ToTable("publications");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Platform).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Mode).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Title).HasMaxLength(100);
            e.Property(x => x.ExternalId).HasMaxLength(120);
            e.Property(x => x.Tags).HasColumnType("text[]");
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ConnectedAccount>().WithMany().HasForeignKey(x => x.AccountId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Render>().WithMany().HasForeignKey(x => x.RenderId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ConfirmedBy).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.VideoId);
            // Mỗi video chỉ có một lần đăng còn hiệu lực trên mỗi nền tảng (docs/schema/14-dang-video.sql).
            e.HasIndex(x => new { x.VideoId, x.Platform }).IsUnique()
                .HasDatabaseName("ux_publications_active")
                .HasFilter("status NOT IN ('Failed', 'Canceled')");
        });

        model.Entity<Species>(e =>
        {
            e.ToTable("species");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.ViName).HasMaxLength(120);
            e.Property(x => x.EnglishName).HasMaxLength(120);
            e.Property(x => x.ScientificName).HasMaxLength(120);
            e.Property(x => x.GbifKey).HasMaxLength(60);
            e.Property(x => x.AcceptedName).HasMaxLength(200).HasDefaultValue("");
            e.Property(x => x.MatchType).HasMaxLength(20).HasDefaultValue("");
            e.ComplexCollection(x => x.Lookalikes, c => c.ToJson());
            // Chỉ mục duy nhất theo lower(scientific_name) (docs/schema/16-loai-vat.sql): EF Core không có
            // cú pháp khai báo chỉ mục theo biểu thức, thêm bằng SQL tay ngay trong migration.
        });

        model.Entity<AiRun>(e =>
        {
            e.ToTable("ai_runs");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Task).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Model).HasMaxLength(60);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.CostUsd).HasColumnType("numeric(10, 4)");
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.CreatedAt);
        });

        model.Entity<NarrationClaim>(e =>
        {
            e.ToTable("claims");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.SourceUrl).HasMaxLength(500).HasDefaultValue("");
            e.Property(x => x.Quote).HasDefaultValue("");
            e.Property(x => x.Verdict).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Note).HasDefaultValue("");
            e.Property(x => x.NarrationHash).HasMaxLength(64).IsFixedLength();
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.VideoId);
        });

        model.Entity<SourcePage>(e =>
        {
            e.ToTable("source_pages");
            e.HasKey(x => x.Url);
            e.Property(x => x.Url).HasMaxLength(500).ValueGeneratedNever();
            e.Property(x => x.Title).HasMaxLength(300);
        });

        model.Entity<MetricSnapshot>(e =>
        {
            e.ToTable("metric_snapshots");
            e.Property(x => x.Id).UseIdentityAlwaysColumn();
            e.Property(x => x.Platform).HasConversion<string>().HasMaxLength(10);
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.VideoId, x.Platform, x.CapturedAt }).IsDescending(false, false, true);
        });

        model.Entity<RetentionCurve>(e =>
        {
            e.ToTable("retention_curves");
            e.HasKey(x => new { x.VideoId, x.Platform });
            e.Property(x => x.Platform).HasConversion<string>().HasMaxLength(10);
            e.ComplexCollection(x => x.Points, c => c.ToJson());
            e.HasOne<Video>().WithMany().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<WeeklyReport>(e =>
        {
            e.ToTable("weekly_reports");
            e.Property(x => x.Numbers).HasColumnType("jsonb");
            e.Property(x => x.Lessons).HasDefaultValue("");
            e.HasOne<Channel>().WithMany().HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ChannelId, x.WeekStart }).IsUnique();
        });

        model.Entity<Series>(e =>
        {
            e.ToTable("series");
            e.HasQueryFilter(x => x.ArchivedAt == null);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.Format).HasMaxLength(20);
            e.Property(x => x.NextEpisode).HasDefaultValue(1);
            e.HasOne<Channel>().WithMany().HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ChannelId);
        });

        UseSnakeCaseColumns(model);
    }

    /// <summary>Tên cột kiểu snake_case cho dễ viết SQL tay trên PostgreSQL.</summary>
    private static void UseSnakeCaseColumns(ModelBuilder model)
    {
        foreach (var entity in model.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
                if (property.Name != nameof(Video.Version))
                    // "group" là từ khóa của SQL nên cột mang tên animal_group.
                    property.SetColumnName(property.Name == nameof(Video.Group) ? "animal_group" : ToSnakeCase(property.Name));

            foreach (var complex in entity.GetComplexProperties())
                complex.ComplexType.SetContainerColumnName(ToSnakeCase(complex.Name));
        }
    }

    private static string ToSnakeCase(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
