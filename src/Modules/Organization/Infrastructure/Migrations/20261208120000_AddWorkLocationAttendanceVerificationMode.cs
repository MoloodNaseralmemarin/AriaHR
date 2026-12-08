using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <summary>
    /// Adds the per-work-location attendance verification mode.
    /// Existing rows default to GPS_ONLY (1) - a mode that never requires a QR code - and locations that
    /// already have QR enabled are promoted to QR_CODE_AND_GPS (2) to preserve their previous behaviour.
    /// </summary>
    [DbContext(typeof(OrganizationDbContext))]
    [Migration("20261208120000_AddWorkLocationAttendanceVerificationMode")]
    public partial class AddWorkLocationAttendanceVerificationMode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AttendanceVerificationMode",
                table: "WorkLocations",
                type: "int",
                nullable: false,
                defaultValue: 1);

            // Preserve the previous behaviour of locations that already issue QR codes.
            migrationBuilder.Sql(
                "UPDATE [WorkLocations] SET [AttendanceVerificationMode] = 2 WHERE [QrCodeEnabled] = 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttendanceVerificationMode",
                table: "WorkLocations");
        }
    }
}
