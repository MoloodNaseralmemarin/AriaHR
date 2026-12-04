using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <summary>
    /// Attendance authentication is now expressed with two methods only:
    /// 1 = GPS only, 2 = GPS + QR code.
    /// The retired QR-only value (0) is converted to GPS + QR, which is what those centers effectively used
    /// before, and existing rows are left untouched otherwise.
    /// </summary>
    [DbContext(typeof(OrganizationDbContext))]
    [Migration("20261204120000_EnforceCenterAttendanceMethod")]
    public partial class EnforceCenterAttendanceMethod : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'[Organizations]', N'AttendanceMethod') IS NOT NULL
    BEGIN
        UPDATE [Organizations]
        SET [AttendanceMethod] = 2
        WHERE [AttendanceMethod] IS NULL OR [AttendanceMethod] NOT IN (1, 2);

        IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Organizations_AttendanceMethod' AND parent_object_id = OBJECT_ID(N'[Organizations]'))
        BEGIN
            ALTER TABLE [Organizations] ADD CONSTRAINT [CK_Organizations_AttendanceMethod] CHECK ([AttendanceMethod] IN (1, 2));
        END
    END
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Organizations_AttendanceMethod' AND parent_object_id = OBJECT_ID(N'[Organizations]'))
    BEGIN
        ALTER TABLE [Organizations] DROP CONSTRAINT [CK_Organizations_AttendanceMethod];
    END
END
");
        }
    }
}
