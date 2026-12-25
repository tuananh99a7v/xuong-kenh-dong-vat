using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XuongKenh.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Species : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "species_id",
                table: "videos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "species_id",
                table: "ideas",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "species",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    vi_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    english_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    scientific_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    gbif_key = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    accepted_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, defaultValue: ""),
                    match_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: ""),
                    checked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    lookalikes = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_species", x => x.id);
                });

            // EF Core không có cú pháp khai báo chỉ mục theo biểu thức (lower(...)) nên thêm bằng SQL tay,
            // đúng docs/schema/16-loai-vat.sql.
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_species_scientific_name_lower ON species (lower(scientific_name));");

            // Database cũ đã có ý tưởng từ trước: tạo loài từ tên khoa học khác nhau rồi gắn vào ý/video
            // tương ứng. Database mới tinh thì bảng ideas còn trống lúc này — DbInitializer làm lại việc
            // này sau khi nạp xong ý mẫu (migration luôn chạy trước khi có ý nào trên database mới).
            migrationBuilder.Sql("""
                INSERT INTO species (id, vi_name, english_name, scientific_name, created_at)
                SELECT gen_random_uuid(), min(animal), min(english_name), min(scientific_name), now()
                FROM ideas WHERE scientific_name <> '' GROUP BY lower(scientific_name);
                """);
            migrationBuilder.Sql("UPDATE ideas i SET species_id = s.id FROM species s WHERE lower(s.scientific_name) = lower(i.scientific_name);");
            migrationBuilder.Sql("UPDATE videos v SET species_id = i.species_id FROM ideas i WHERE i.id = v.idea_id;");

            migrationBuilder.CreateIndex(
                name: "IX_videos_species_id",
                table: "videos",
                column: "species_id");

            migrationBuilder.CreateIndex(
                name: "IX_ideas_species_id",
                table: "ideas",
                column: "species_id");

            migrationBuilder.AddForeignKey(
                name: "FK_ideas_species_species_id",
                table: "ideas",
                column: "species_id",
                principalTable: "species",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_videos_species_species_id",
                table: "videos",
                column: "species_id",
                principalTable: "species",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ideas_species_species_id",
                table: "ideas");

            migrationBuilder.DropForeignKey(
                name: "FK_videos_species_species_id",
                table: "videos");

            migrationBuilder.DropTable(
                name: "species");

            migrationBuilder.DropIndex(
                name: "IX_videos_species_id",
                table: "videos");

            migrationBuilder.DropIndex(
                name: "IX_ideas_species_id",
                table: "ideas");

            migrationBuilder.DropColumn(
                name: "species_id",
                table: "videos");

            migrationBuilder.DropColumn(
                name: "species_id",
                table: "ideas");
        }
    }
}
