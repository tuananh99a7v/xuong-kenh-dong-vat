using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XuongKenh.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SceneClipsAndEditSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "edit_settings",
                columns: table => new
                {
                    video_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pause_ms = table.Column<int>(type: "integer", nullable: false),
                    show_subtitles = table.Column<bool>(type: "boolean", nullable: false),
                    show_on_screen_text = table.Column<bool>(type: "boolean", nullable: false),
                    music_asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    music_db = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_edit_settings", x => x.video_id);
                    table.CheckConstraint("ck_edit_settings_music_db", "music_db BETWEEN -40 AND 0");
                    table.CheckConstraint("ck_edit_settings_pause_ms", "pause_ms BETWEEN 0 AND 3000");
                    table.ForeignKey(
                        name: "FK_edit_settings_media_assets_music_asset_id",
                        column: x => x.music_asset_id,
                        principalTable: "media_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_edit_settings_videos_video_id",
                        column: x => x.video_id,
                        principalTable: "videos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "scene_clips",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    video_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    in_ms = table.Column<int>(type: "integer", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: true),
                    fit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    focus_x = table.Column<double>(type: "double precision", nullable: false),
                    species_ok = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scene_clips", x => x.id);
                    table.CheckConstraint("ck_scene_clips_duration_ms", "duration_ms > 0");
                    table.CheckConstraint("ck_scene_clips_focus_x", "focus_x BETWEEN 0 AND 1");
                    table.CheckConstraint("ck_scene_clips_in_ms", "in_ms >= 0");
                    table.ForeignKey(
                        name: "FK_scene_clips_media_assets_asset_id",
                        column: x => x.asset_id,
                        principalTable: "media_assets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_scene_clips_videos_video_id",
                        column: x => x.video_id,
                        principalTable: "videos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_edit_settings_music_asset_id",
                table: "edit_settings",
                column: "music_asset_id");

            migrationBuilder.CreateIndex(
                name: "IX_scene_clips_asset_id",
                table: "scene_clips",
                column: "asset_id");

            migrationBuilder.CreateIndex(
                name: "IX_scene_clips_video_id_scene_id_sort_order",
                table: "scene_clips",
                columns: new[] { "video_id", "scene_id", "sort_order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "edit_settings");

            migrationBuilder.DropTable(
                name: "scene_clips");
        }
    }
}
