using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using XuongKenh.Api.Data;

namespace XuongKenh.Tests;

/// <summary>Migration ChannelsAndSceneIds chạy trên dữ liệu có từ trước, không phải database trống.</summary>
public sealed class MigrationTests : IAsyncLifetime
{
    private const string AdminConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh;Username=xuong_kenh;Password=xuong_kenh_dev";
    private const string ConnectionString = "Host=localhost;Port=5433;Database=xuong_kenh_migration_test;Username=xuong_kenh;Password=xuong_kenh_dev";

    public async Task InitializeAsync()
    {
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_migration_test WITH (FORCE)", admin).ExecuteNonQueryAsync();
        await new NpgsqlCommand("CREATE DATABASE xuong_kenh_migration_test", admin).ExecuteNonQueryAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using var admin = new NpgsqlConnection(AdminConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand("DROP DATABASE IF EXISTS xuong_kenh_migration_test WITH (FORCE)", admin).ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Giu_nguyen_du_lieu_cu_va_sinh_ma_canh_khong_trung()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options;

        await using (var db = new AppDbContext(options))
            await Migrator(db).MigrateAsync("20261224044218_InitialCreate");

        await using (var raw = new NpgsqlConnection(ConnectionString))
        {
            await raw.OpenAsync();
            await new NpgsqlCommand("""
                INSERT INTO channel_settings (id, name, angle, post_days, post_time, pace)
                VALUES (1, 'Kênh thử', 'Vui vẻ', '{2,4,0}', '19:00', 3.5);
                """, raw).ExecuteNonQueryAsync();

            await new NpgsqlCommand("""
                INSERT INTO videos (id, idea_id, title, animal_group, format, stage, publish_date, caption, tags, facts, caution,
                    personal_prompt, sources_unchecked, ai_draft, done_checks, created_at, updated_at, deleted_at, credits, scenes, sources)
                VALUES
                    ('11111111-1111-1111-1111-111111111111', NULL, 'Video Một', 'thu', 'su-that', 'Writing', NULL, '', '', '', '', '',
                        false, false, '{}', now(), now(), NULL, '[]',
                        '[{"Narration":"Một A","OnScreenText":"","Footage":"","Keyword":""},{"Narration":"Một B","OnScreenText":"","Footage":"","Keyword":""}]', '[]'),
                    ('22222222-2222-2222-2222-222222222222', NULL, 'Video Hai', 'thu', 'su-that', 'Writing', NULL, '', '', '', '', '',
                        false, false, '{}', now(), now(), NULL, '[]',
                        '[{"Narration":"Hai A","OnScreenText":"","Footage":"","Keyword":""}]', '[]');
                """, raw).ExecuteNonQueryAsync();
        }

        await using (var db = new AppDbContext(options))
            await Migrator(db).MigrateAsync();

        await using var verify = new AppDbContext(options);
        var channel = await verify.Channels.IgnoreQueryFilters().SingleAsync();
        Assert.Equal("Kênh thử", channel.Name);
        Assert.Equal("Vui vẻ", channel.Angle);

        var one = await verify.Videos.IgnoreQueryFilters().SingleAsync(x => x.Title == "Video Một");
        var two = await verify.Videos.IgnoreQueryFilters().SingleAsync(x => x.Title == "Video Hai");

        Assert.Equal(["Một A", "Một B"], one.Scenes.Select(x => x.Narration));
        Assert.Equal(["Hai A"], two.Scenes.Select(x => x.Narration));
        Assert.Equal(channel.Id, one.ChannelId);
        Assert.Equal(channel.Id, two.ChannelId);

        var allIds = one.Scenes.Concat(two.Scenes).Select(x => x.Id).ToList();
        Assert.All(allIds, id => Assert.NotEqual(Guid.Empty, id));
        Assert.Equal(allIds.Count, allIds.Distinct().Count());
    }

    private static IMigrator Migrator(AppDbContext db) =>
        ((IInfrastructure<IServiceProvider>)db).Instance.GetRequiredService<IMigrator>();
}
