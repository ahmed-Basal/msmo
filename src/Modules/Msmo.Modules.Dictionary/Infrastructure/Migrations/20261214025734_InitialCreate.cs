using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Msmo.Modules.Dictionary.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214025734_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "dictionary");

        migrationBuilder.CreateTable(
            name: "faq_items",
            schema: "dictionary",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                QuestionAr = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                AnswerAr = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_faq_items", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "sign_categories",
            schema: "dictionary",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                NameAr = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                NameEn = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sign_categories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "sign_words",
            schema: "dictionary",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                WordAr = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                WordEn = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                MediaUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                ThumbnailUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                CloudinaryPublicId = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_sign_words", x => x.Id);
                table.ForeignKey(
                    name: "FK_sign_words_sign_categories_CategoryId",
                    column: x => x.CategoryId,
                    principalSchema: "dictionary",
                    principalTable: "sign_categories",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_sign_categories_Slug",
            schema: "dictionary",
            table: "sign_categories",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_sign_words_CategoryId_WordAr",
            schema: "dictionary",
            table: "sign_words",
            columns: new[] { "CategoryId", "WordAr" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "faq_items",
            schema: "dictionary");

        migrationBuilder.DropTable(
            name: "sign_words",
            schema: "dictionary");

        migrationBuilder.DropTable(
            name: "sign_categories",
            schema: "dictionary");
    }
}
