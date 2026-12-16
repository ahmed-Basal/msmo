using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Msmo.Modules.Doctors.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214025721_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "doctors");

        migrationBuilder.CreateTable(
            name: "doctor_profiles",
            schema: "doctors",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Title = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Specialty = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                ClinicAddress = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                ClinicHoursSummary = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                ClinicPhone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ConsultationFee = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                IsAcceptingBookings = table.Column<bool>(type: "boolean", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_doctor_profiles", x => x.UserId);
            });

        migrationBuilder.CreateTable(
            name: "clinic_working_hours",
            schema: "doctors",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DoctorId = table.Column<Guid>(type: "uuid", nullable: false),
                DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                SlotDurationMinutes = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_clinic_working_hours", x => x.Id);
                table.ForeignKey(
                    name: "FK_clinic_working_hours_doctor_profiles_DoctorId",
                    column: x => x.DoctorId,
                    principalSchema: "doctors",
                    principalTable: "doctor_profiles",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_clinic_working_hours_DoctorId_DayOfWeek",
            schema: "doctors",
            table: "clinic_working_hours",
            columns: new[] { "DoctorId", "DayOfWeek" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "clinic_working_hours",
            schema: "doctors");

        migrationBuilder.DropTable(
            name: "doctor_profiles",
            schema: "doctors");
    }
}
