using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XuongKenh.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class TtsVoice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "tts_rate",
                table: "channels",
                type: "double precision",
                nullable: false,
                defaultValue: 1.0);

            migrationBuilder.AddColumn<string>(
                name: "tts_voice",
                table: "channels",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "tts_usage",
                columns: table => new
                {
                    provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    month = table.Column<DateOnly>(type: "date", nullable: false),
                    characters = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tts_usage", x => new { x.provider, x.month });
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_channels_tts_rate",
                table: "channels",
                sql: "tts_rate BETWEEN 0.5 AND 2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tts_usage");

            migrationBuilder.DropCheckConstraint(
                name: "ck_channels_tts_rate",
                table: "channels");

            migrationBuilder.DropColumn(
                name: "tts_rate",
                table: "channels");

            migrationBuilder.DropColumn(
                name: "tts_voice",
                table: "channels");
        }
    }
}
