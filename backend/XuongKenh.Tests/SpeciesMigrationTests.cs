using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using XuongKenh.Api.Data;

namespace XuongKenh.Tests;

/// <summary>Migration Species chạy trên database đã có sẵn ý tưởng (đường nâng cấp) — database mới tinh
/// (chưa có ý nào lúc migration chạy) được bù lại ở DbInitializer, xem SpeciesEndpointsTests cho đường đó.</summary>
public sealed class SpeciesMigrationTests : IAsyncLifetime
{
    private const string AdminConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh;Username=xuong_kenh;Password=xuong_kenh_dev";
    private const string ConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh_species_migration_test;Username=xuong_kenh;Password=xuong_kenh_dev";

    public async Task InitializeAsync()
    {
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_species_migration_test WITH (FORCE)", admin).ExecuteNonQueryAsync();
        await new NpgsqlCommand("CREATE DATABASE xuong_kenh_species_migration_test", admin).ExecuteNonQueryAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_species_migration_test WITH (FORCE)", admin).ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Tao_loai_tu_ten_khoa_hoc_khac_nhau_khong_phan_biet_hoa_thuong_va_gan_vao_y_video()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options;

        await using (var db = new AppDbContext(options))
            await Migrator(db).MigrateAsync("20261225042857_Publications");

        Guid videoId;
        await using (var raw = new NpgsqlConnection(ConnectionString))
        {
            await raw.OpenAsync();
            var channelId = (await new NpgsqlCommand(
                "INSERT INTO channels (id, name, angle, post_days, post_time, pace, created_at) VALUES (gen_random_uuid(), '', '', '{2,4,0}', '19:00', 3.5, now()) RETURNING id",
                raw).ExecuteScalarAsync())!;

            // Hai ý cùng tên khoa học (khác hoa thường) phải gộp thành một loài; một ý tên khoa học rỗng
            // (ý tự thêm, không qua CreateIdeaRequest) không được tạo loài.
            await new NpgsqlCommand("""
                INSERT INTO ideas (id, animal_group, format, animal, english_name, scientific_name, hook, fact, caution, angle,
                    keywords, sources, origin, is_checked, is_breaking, created_at)
                VALUES
                    ('y-1', 'thu', 'su-that', 'Sao la', 'Saola', 'Pseudoryx nghetinhensis', '', '', '', '', '{}', '[]', 'Seed', true, false, now()),
                    ('y-2', 'thu', 'su-that', 'Sao la hai', 'Saola', 'pseudoryx NGHETINHENSIS', '', '', '', '', '{}', '[]', 'Seed', true, false, now()),
                    ('y-3', 'thu', 'su-that', 'Chưa rõ loài', '', '', '', '', '', '', '{}', '[]', 'Me', true, false, now());
                """, raw).ExecuteNonQueryAsync();

            videoId = Guid.NewGuid();
            var insertVideo = new NpgsqlCommand("""
                INSERT INTO videos (id, channel_id, idea_id, title, animal_group, format, stage, publish_date, caption, tags, facts, caution,
                    personal_prompt, sources_unchecked, ai_draft, done_checks, created_at, updated_at, credits, scenes, sources)
                VALUES (@videoId, @channelId, 'y-1', 'Video từ ý 1', 'thu', 'su-that', 'Writing', NULL, '', '', '', '', '',
                    false, false, '{}', now(), now(), '[]', '[]', '[]');
                """, raw);
            insertVideo.Parameters.AddWithValue("videoId", videoId);
            insertVideo.Parameters.AddWithValue("channelId", channelId);
            await insertVideo.ExecuteNonQueryAsync();
        }

        await using (var db = new AppDbContext(options))
            await Migrator(db).MigrateAsync();

        await using var verify = new AppDbContext(options);
        var species = await verify.Species.ToListAsync();
        Assert.Single(species); // y-1 và y-2 gộp lại, y-3 (tên khoa học rỗng) không tạo loài
        Assert.Equal("Pseudoryx nghetinhensis", species[0].ScientificName);

        var idea1 = await verify.Ideas.AsNoTracking().SingleAsync(x => x.Id == "y-1");
        var idea2 = await verify.Ideas.AsNoTracking().SingleAsync(x => x.Id == "y-2");
        var idea3 = await verify.Ideas.AsNoTracking().SingleAsync(x => x.Id == "y-3");
        Assert.Equal(species[0].Id, idea1.SpeciesId);
        Assert.Equal(species[0].Id, idea2.SpeciesId);
        Assert.Null(idea3.SpeciesId);

        var video = await verify.Videos.AsNoTracking().SingleAsync(x => x.Id == videoId);
        Assert.Equal(species[0].Id, video.SpeciesId); // video lấy loài theo ý gốc (idea_id = y-1)
    }

    [Fact]
    public async Task Hai_loai_ten_khoa_hoc_khac_hoa_thuong_khong_tao_duoc_trung()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString.Replace("species_migration_test", "species_migration_test2")).Options;
        await using (var admin = new NpgsqlConnection(AdminConnectionString))
        {
            await admin.OpenAsync();
            await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_species_migration_test2 WITH (FORCE)", admin).ExecuteNonQueryAsync();
            await new NpgsqlCommand("CREATE DATABASE xuong_kenh_species_migration_test2", admin).ExecuteNonQueryAsync();
        }
        try
        {
            await using (var db = new AppDbContext(options))
                await Migrator(db).MigrateAsync();

            await using var verify = new AppDbContext(options);
            verify.Species.Add(new XuongKenh.Api.Domain.Species
            {
                Id = Guid.NewGuid(), ViName = "Sao la", EnglishName = "Saola", ScientificName = "Pseudoryx nghetinhensis", CreatedAt = DateTimeOffset.UtcNow,
            });
            await verify.SaveChangesAsync();

            verify.Species.Add(new XuongKenh.Api.Domain.Species
            {
                Id = Guid.NewGuid(), ViName = "Sao la 2", EnglishName = "Saola", ScientificName = "PSEUDORYX NGHETINHENSIS", CreatedAt = DateTimeOffset.UtcNow,
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => verify.SaveChangesAsync());
        }
        finally
        {
            await using var admin = new NpgsqlConnection(AdminConnectionString);
            await admin.OpenAsync();
            await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_species_migration_test2 WITH (FORCE)", admin).ExecuteNonQueryAsync();
        }
    }

    private static IMigrator Migrator(AppDbContext db) =>
        ((IInfrastructure<IServiceProvider>)db).Instance.GetRequiredService<IMigrator>();
}
