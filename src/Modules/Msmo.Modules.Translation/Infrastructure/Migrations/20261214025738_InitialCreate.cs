using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Msmo.Modules.Translation.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214025738_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "translation");

        migrationBuilder.CreateTable(
            name: "translation_records",
            schema: "translation",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Direction = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                InputText = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                OutputText = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                OutputSignPayloadJson = table.Column<string>(type: "text", nullable: true),
                DurationMs = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_translation_records", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_translation_records_UserId_CreatedAt",
            schema: "translation",
            table: "translation_records",
            columns: new[] { "UserId", "CreatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "translation_records",
            schema: "translation");
    }
}
