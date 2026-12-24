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
            e.HasIndex(x => x.Group);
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
            e.ToTable("videos");
            e.HasQueryFilter(x => x.DeletedAt == null);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Group).HasMaxLength(20);
            e.Property(x => x.Format).HasMaxLength(20);
            e.Property(x => x.Stage).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.Version).IsRowVersion();
            e.ComplexCollection(x => x.Scenes, c => c.ToJson());
            e.ComplexCollection(x => x.Sources, c => c.ToJson());
            e.ComplexCollection(x => x.Credits, c => c.ToJson());
            e.HasOne(x => x.Idea).WithMany().HasForeignKey(x => x.IdeaId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Channel>().WithMany().HasForeignKey(x => x.ChannelId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Posts).WithOne().HasForeignKey(x => x.VideoId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.PublishDate);
            e.HasIndex(x => x.ChannelId);
        });

        model.Entity<VideoPost>(e =>
        {
            e.ToTable("video_posts");
            e.HasKey(x => new { x.VideoId, x.Platform });
            e.Property(x => x.Platform).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Url).HasMaxLength(500);
            e.Ignore(x => x.IsEmpty);
        });

        model.Entity<Channel>(e =>
        {
            e.ToTable("channels");
            e.HasQueryFilter(x => x.ArchivedAt == null);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Name).HasMaxLength(60);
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
