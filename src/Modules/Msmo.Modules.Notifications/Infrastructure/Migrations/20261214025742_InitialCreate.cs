using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Msmo.Modules.Notifications.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214025742_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "notifications");

        migrationBuilder.CreateTable(
            name: "notification_items",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TitleAr = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                BodyAr = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                MetadataJson = table.Column<string>(type: "text", nullable: true),
                IsRead = table.Column<bool>(type: "boolean", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_notification_items", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "user_device_tokens",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                FcmToken = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                Platform = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_device_tokens", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_notification_items_UserId_IsRead_CreatedAt",
            schema: "notifications",
            table: "notification_items",
            columns: new[] { "UserId", "IsRead", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_user_device_tokens_FcmToken",
            schema: "notifications",
            table: "user_device_tokens",
            column: "FcmToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_user_device_tokens_UserId",
            schema: "notifications",
            table: "user_device_tokens",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "notification_items",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "user_device_tokens",
            schema: "notifications");
    }
}
