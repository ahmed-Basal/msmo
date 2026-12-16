using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Msmo.Modules.Bookings.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214025725_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "bookings");

        migrationBuilder.CreateTable(
            name: "bookings",
            schema: "bookings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PatientId = table.Column<Guid>(type: "uuid", nullable: false),
                DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                DurationMinutes = table.Column<int>(type: "integer", nullable: false),
                Complaint = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CancelledBy = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                FeeSnapshot = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                PaymentMethod = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_bookings", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_bookings_doctor_slot_active",
            schema: "bookings",
            table: "bookings",
            columns: new[] { "DoctorId", "ScheduledAt" },
            unique: true,
            filter: "\"Status\" IN ('Pending', 'Accepted')");

        migrationBuilder.CreateIndex(
            name: "IX_bookings_DoctorId_Status_ScheduledAt",
            schema: "bookings",
            table: "bookings",
            columns: new[] { "DoctorId", "Status", "ScheduledAt" });

        migrationBuilder.CreateIndex(
            name: "IX_bookings_PatientId",
            schema: "bookings",
            table: "bookings",
            column: "PatientId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "bookings",
            schema: "bookings");
    }
}
