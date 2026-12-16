using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Msmo.Modules.Chat.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214025729_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "chat");

        migrationBuilder.CreateTable(
            name: "conversations",
            schema: "chat",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                LastMessagePreview = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                LastMessageAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_conversations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "chat_messages",
            schema: "chat",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                SenderId = table.Column<Guid>(type: "uuid", nullable: false),
                Content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                DeliveryStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DeliveredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_chat_messages", x => x.Id);
                table.ForeignKey(
                    name: "FK_chat_messages_conversations_ConversationId",
                    column: x => x.ConversationId,
                    principalSchema: "chat",
                    principalTable: "conversations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_chat_messages_ConversationId_SentAt",
            schema: "chat",
            table: "chat_messages",
            columns: new[] { "ConversationId", "SentAt" });

        migrationBuilder.CreateIndex(
            name: "IX_conversations_PatientId_DoctorId",
            schema: "chat",
            table: "conversations",
            columns: new[] { "PatientId", "DoctorId" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "chat_messages",
            schema: "chat");

        migrationBuilder.DropTable(
            name: "conversations",
            schema: "chat");
    }
}
