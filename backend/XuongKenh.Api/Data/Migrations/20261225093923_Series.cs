using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XuongKenh.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Series : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "episode_no",
                table: "videos",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "series_id",
                table: "videos",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "series",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    format = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    opening = table.Column<string>(type: "text", nullable: false),
                    closing = table.Column<string>(type: "text", nullable: false),
                    next_episode = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_series", x => x.id);
                    table.ForeignKey(
                        name: "FK_series_channels_channel_id",
                        column: x => x.channel_id,
                        principalTable: "channels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_videos_episode",
                table: "videos",
                columns: new[] { "series_id", "episode_no" },
                unique: true,
                filter: "series_id IS NOT NULL AND deleted_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_videos_episode_no",
                table: "videos",
                sql: "episode_no > 0");

            migrationBuilder.CreateIndex(
                name: "IX_series_channel_id",
                table: "series",
                column: "channel_id");

            migrationBuilder.AddForeignKey(
                name: "FK_videos_series_series_id",
                table: "videos",
                column: "series_id",
                principalTable: "series",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_videos_series_series_id",
                table: "videos");

            migrationBuilder.DropTable(
                name: "series");

            migrationBuilder.DropIndex(
                name: "ux_videos_episode",
                table: "videos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_videos_episode_no",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "episode_no",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "series_id",
                table: "videos");
        }
    }
}
