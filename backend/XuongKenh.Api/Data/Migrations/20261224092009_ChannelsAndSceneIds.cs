using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XuongKenh.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ChannelsAndSceneIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "channels",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    angle = table.Column<string>(type: "text", nullable: false),
                    post_days = table.Column<List<int>>(type: "integer[]", nullable: false),
                    post_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    pace = table.Column<double>(type: "double precision", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_channels", x => x.id);
                });

            migrationBuilder.Sql("""
                INSERT INTO channels (id, name, angle, post_days, post_time, pace, created_at)
                SELECT gen_random_uuid(), name, angle, post_days, post_time, pace, now() FROM channel_settings;
                """);
            // Database chưa có thiết lập nào thì vẫn phải có một kênh.
            migrationBuilder.Sql("""
                INSERT INTO channels (id, name, angle, post_days, post_time, pace, created_at)
                SELECT gen_random_uuid(), '', '', '{2,4,0}', '19:00', 3.5, now() WHERE NOT EXISTS (SELECT 1 FROM channels);
                """);

            migrationBuilder.DropTable(
                name: "channel_settings");

            migrationBuilder.AddColumn<Guid>(
                name: "channel_id",
                table: "videos",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE videos SET channel_id = (SELECT id FROM channels ORDER BY created_at LIMIT 1);");

            migrationBuilder.AlterColumn<Guid>(
                name: "channel_id",
                table: "videos",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_videos_channel_id",
                table: "videos",
                column: "channel_id");

            migrationBuilder.AddForeignKey(
                name: "FK_videos_channels_channel_id",
                table: "videos",
                column: "channel_id",
                principalTable: "channels",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Khóa trong jsonb viết hoa chữ đầu vì EF Core dùng tên thuộc tính C#.
            migrationBuilder.Sql("""
                UPDATE videos v SET scenes = (
                    SELECT coalesce(jsonb_agg(s.value || jsonb_build_object('Id', gen_random_uuid()) ORDER BY s.ordinality), '[]')
                    FROM jsonb_array_elements(v.scenes) WITH ORDINALITY s);
                """);
            migrationBuilder.Sql("""
                UPDATE script_templates t SET scenes = (
                    SELECT coalesce(jsonb_agg(s.value || jsonb_build_object('Id', gen_random_uuid()) ORDER BY s.ordinality), '[]')
                    FROM jsonb_array_elements(t.scenes) WITH ORDINALITY s);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_videos_channels_channel_id",
                table: "videos");

            migrationBuilder.DropIndex(
                name: "IX_videos_channel_id",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "channel_id",
                table: "videos");

            migrationBuilder.CreateTable(
                name: "channel_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    angle = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    pace = table.Column<double>(type: "double precision", nullable: false),
                    post_days = table.Column<List<int>>(type: "integer[]", nullable: false),
                    post_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_channel_settings", x => x.id);
                    table.CheckConstraint("ck_channel_settings_single", "id = 1");
                });

            migrationBuilder.Sql("""
                INSERT INTO channel_settings (id, name, angle, post_days, post_time, pace)
                SELECT 1, name, angle, post_days, post_time, pace FROM channels ORDER BY created_at LIMIT 1;
                """);

            migrationBuilder.DropTable(
                name: "channels");
        }
    }
}
