using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    [DbContext(typeof(OrganizationDbContext))]
    [Migration("20261202120000_AddAttendanceMethod")]
    public partial class AddAttendanceMethod : Migration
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
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'[Organizations]', N'AttendanceMethod') IS NOT NULL
    BEGIN
        IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_Organizations_AttendanceMethod' AND parent_object_id = OBJECT_ID(N'[Organizations]'))
            ALTER TABLE [Organizations] DROP CONSTRAINT [DF_Organizations_AttendanceMethod];
        ALTER TABLE [Organizations] DROP COLUMN [AttendanceMethod];
    END
END
");
        }
    }
}
