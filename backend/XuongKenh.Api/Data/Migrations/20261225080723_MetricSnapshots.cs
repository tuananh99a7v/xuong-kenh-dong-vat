using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace XuongKenh.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class MetricSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "hook_type",
                table: "videos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "published_at",
                table: "video_posts",
                type: "timestamp with time zone",
                nullable: true);

            // Video đã đăng trước đây: lấy ngày xếp lịch cộng giờ đăng của kênh, theo giờ Việt Nam.
            migrationBuilder.Sql("""
                UPDATE video_posts p SET published_at = (v.publish_date + c.post_time) AT TIME ZONE 'Asia/Ho_Chi_Minh'
                FROM videos v JOIN channels c ON c.id = v.channel_id
                WHERE v.id = p.video_id AND p.url <> '' AND v.publish_date IS NOT NULL
                    AND v.publish_date + c.post_time < now() AT TIME ZONE 'Asia/Ho_Chi_Minh';
                """);

            migrationBuilder.CreateTable(
                name: "metric_snapshots",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    video_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    captured_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    age_hours = table.Column<int>(type: "integer", nullable: true),
                    views = table.Column<long>(type: "bigint", nullable: true),
                    engaged_views = table.Column<long>(type: "bigint", nullable: true),
                    likes = table.Column<long>(type: "bigint", nullable: true),
                    comments = table.Column<long>(type: "bigint", nullable: true),
                    shares = table.Column<long>(type: "bigint", nullable: true),
                    average_view_percentage = table.Column<double>(type: "double precision", nullable: true),
                    average_view_seconds = table.Column<double>(type: "double precision", nullable: true),
                    new_followers = table.Column<long>(type: "bigint", nullable: true),
                    is_manual = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_metric_snapshots", x => x.id);
                    table.ForeignKey(
                        name: "FK_metric_snapshots_videos_video_id",
                        column: x => x.video_id,
                        principalTable: "videos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "retention_curves",
                columns: table => new
                {
                    video_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    points = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_retention_curves", x => new { x.video_id, x.platform });
                    table.ForeignKey(
                        name: "FK_retention_curves_videos_video_id",
                        column: x => x.video_id,
                        principalTable: "videos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_metric_snapshots_video_id_platform_captured_at",
                table: "metric_snapshots",
                columns: new[] { "video_id", "platform", "captured_at" },
                descending: new[] { false, false, true });

            // Số đã ghi tay trước đây thành mốc đầu tiên.
            migrationBuilder.Sql("""
                INSERT INTO metric_snapshots (video_id, platform, captured_at, views, likes, average_view_percentage, new_followers, is_manual)
                SELECT video_id, platform, now(), views, likes, retention, new_followers, true FROM video_posts
                WHERE views IS NOT NULL OR likes IS NOT NULL OR retention IS NOT NULL OR new_followers IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "metric_snapshots");

            migrationBuilder.DropTable(
                name: "retention_curves");

            migrationBuilder.DropColumn(
                name: "hook_type",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "published_at",
                table: "video_posts");
        }
    }
}
