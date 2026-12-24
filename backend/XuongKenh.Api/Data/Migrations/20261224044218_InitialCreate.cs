using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XuongKenh.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "channel_settings",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    angle = table.Column<string>(type: "text", nullable: false),
                    post_days = table.Column<List<int>>(type: "integer[]", nullable: false),
                    post_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    pace = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_channel_settings", x => x.id);
                    table.CheckConstraint("ck_channel_settings_single", "id = 1");
                });

            migrationBuilder.CreateTable(
                name: "ideas",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    animal_group = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    format = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    animal = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    english_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    scientific_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    hook = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    fact = table.Column<string>(type: "text", nullable: false),
                    caution = table.Column<string>(type: "text", nullable: false),
                    angle = table.Column<string>(type: "text", nullable: false),
                    keywords = table.Column<List<string>>(type: "text[]", nullable: false),
                    origin = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    is_checked = table.Column<bool>(type: "boolean", nullable: false),
                    is_breaking = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sources = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ideas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "script_templates",
                columns: table => new
                {
                    idea_id = table.Column<string>(type: "character varying(60)", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    footage_note = table.Column<string>(type: "text", nullable: false),
                    personal_prompt = table.Column<string>(type: "text", nullable: false),
                    caption = table.Column<string>(type: "text", nullable: false),
                    tags = table.Column<string>(type: "text", nullable: false),
                    scenes = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_script_templates", x => x.idea_id);
                    table.ForeignKey(
                        name: "FK_script_templates_ideas_idea_id",
                        column: x => x.idea_id,
                        principalTable: "ideas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "videos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    idea_id = table.Column<string>(type: "character varying(60)", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    animal_group = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    format = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    stage = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    publish_date = table.Column<DateOnly>(type: "date", nullable: true),
                    caption = table.Column<string>(type: "text", nullable: false),
                    tags = table.Column<string>(type: "text", nullable: false),
                    facts = table.Column<string>(type: "text", nullable: false),
                    caution = table.Column<string>(type: "text", nullable: false),
                    personal_prompt = table.Column<string>(type: "text", nullable: false),
                    sources_unchecked = table.Column<bool>(type: "boolean", nullable: false),
                    ai_draft = table.Column<bool>(type: "boolean", nullable: false),
                    done_checks = table.Column<List<string>>(type: "text[]", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    credits = table.Column<string>(type: "jsonb", nullable: false),
                    scenes = table.Column<string>(type: "jsonb", nullable: false),
                    sources = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_videos", x => x.id);
                    table.ForeignKey(
                        name: "FK_videos_ideas_idea_id",
                        column: x => x.idea_id,
                        principalTable: "ideas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "video_posts",
                columns: table => new
                {
                    video_id = table.Column<Guid>(type: "uuid", nullable: false),
                    platform = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    views = table.Column<long>(type: "bigint", nullable: true),
                    retention = table.Column<double>(type: "double precision", nullable: true),
                    likes = table.Column<long>(type: "bigint", nullable: true),
                    new_followers = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_video_posts", x => new { x.video_id, x.platform });
                    table.ForeignKey(
                        name: "FK_video_posts_videos_video_id",
                        column: x => x.video_id,
                        principalTable: "videos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ideas_animal_group",
                table: "ideas",
                column: "animal_group");

            migrationBuilder.CreateIndex(
                name: "IX_videos_idea_id",
                table: "videos",
                column: "idea_id");

            migrationBuilder.CreateIndex(
                name: "IX_videos_publish_date",
                table: "videos",
                column: "publish_date");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "channel_settings");

            migrationBuilder.DropTable(
                name: "script_templates");

            migrationBuilder.DropTable(
                name: "video_posts");

            migrationBuilder.DropTable(
                name: "videos");

            migrationBuilder.DropTable(
                name: "ideas");
        }
    }
}
