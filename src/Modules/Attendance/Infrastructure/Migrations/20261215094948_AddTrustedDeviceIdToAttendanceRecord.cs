using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Attendance.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTrustedDeviceIdToAttendanceRecord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TrustedDeviceId",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TrustedDeviceId_CheckInTime",
                table: "AttendanceRecords",
                columns: new[] { "TrustedDeviceId", "CheckInTime" },
                filter: "[TrustedDeviceId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_TrustedDeviceId_CheckInTime",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "TrustedDeviceId",
                table: "AttendanceRecords");
        }
    }
}
