using System;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Attendance.Infrastructure.Migrations
{
    /// <summary>
    /// Adds TrustedDeviceId and DeviceValidated columns to AttendanceRecords.
    /// </summary>
    [DbContext(typeof(AttendanceDbContext))]
    [Migration("20261217120000_AddAttendanceDeviceBindingColumns")]
    public partial class AddAttendanceDeviceBindingColumns : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TrustedDeviceId",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "DeviceValidated",
                table: "AttendanceRecords",
                type: "bit",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_EmployeeId_TrustedDeviceId",
                table: "AttendanceRecords",
                columns: new[] { "EmployeeId", "TrustedDeviceId" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_EmployeeId_TrustedDeviceId",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(name: "TrustedDeviceId", table: "AttendanceRecords");
            migrationBuilder.DropColumn(name: "DeviceValidated", table: "AttendanceRecords");
        }
    }
}