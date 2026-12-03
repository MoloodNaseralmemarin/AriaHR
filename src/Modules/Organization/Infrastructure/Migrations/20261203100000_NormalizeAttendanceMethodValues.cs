using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <summary>
    /// Normalizes the center-level attendance authentication method to the two supported values.
    /// The retired QR_ONLY value (0) and any unexpected value fall back to GPS_AND_QR (2), which is the
    /// authentication behaviour the canonical scan endpoint has always enforced in production.
    /// GPS_ONLY centers (1) are preserved as they are.
    /// </summary>
    [DbContext(typeof(OrganizationDbContext))]
    [Migration("20261203100000_NormalizeAttendanceMethodValues")]
    public partial class NormalizeAttendanceMethodValues : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'[Organizations]', N'AttendanceMethod') IS NULL
    BEGIN
        ALTER TABLE [Organizations] ADD [AttendanceMethod] int NOT NULL CONSTRAINT [DF_Organizations_AttendanceMethod] DEFAULT(2);
    END

    UPDATE [Organizations] SET [AttendanceMethod] = 2 WHERE [AttendanceMethod] NOT IN (1, 2);

    IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_Organizations_AttendanceMethod' AND parent_object_id = OBJECT_ID(N'[Organizations]'))
        ALTER TABLE [Organizations] DROP CONSTRAINT [DF_Organizations_AttendanceMethod];

    ALTER TABLE [Organizations] ADD CONSTRAINT [DF_Organizations_AttendanceMethod] DEFAULT(2) FOR [AttendanceMethod];
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The retired QR_ONLY value cannot be reconstructed from GPS_AND_QR centers, so only the
            // default constraint is restored.
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_Organizations_AttendanceMethod' AND parent_object_id = OBJECT_ID(N'[Organizations]'))
        ALTER TABLE [Organizations] DROP CONSTRAINT [DF_Organizations_AttendanceMethod];

    ALTER TABLE [Organizations] ADD CONSTRAINT [DF_Organizations_AttendanceMethod] DEFAULT(2) FOR [AttendanceMethod];
END
");
        }
    }
}
