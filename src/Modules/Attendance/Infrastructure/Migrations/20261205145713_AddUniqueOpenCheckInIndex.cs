using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Attendance.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261205145713_AddUniqueOpenCheckInIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRecords_EmployeeId",
            table: "AttendanceRecords",
            column: "EmployeeId",
            unique: true,
            filter: "[CheckOutTime] IS NULL AND [IsDeleted] = 0");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AttendanceRecords_EmployeeId",
            table: "AttendanceRecords");
    }
}
