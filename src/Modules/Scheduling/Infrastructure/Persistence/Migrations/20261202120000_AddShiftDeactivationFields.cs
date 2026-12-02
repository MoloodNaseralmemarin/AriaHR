using AriaHR.Modules.Scheduling.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Scheduling.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(SchedulingDbContext))]
    [Migration("20261202120000_AddShiftDeactivationFields")]
    public partial class AddShiftDeactivationFields : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Shifts]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'[Shifts]', N'DeactivationReason') IS NULL
        ALTER TABLE [Shifts] ADD [DeactivationReason] nvarchar(max) NULL;

    IF COL_LENGTH(N'[Shifts]', N'DeactivatedAtUtc') IS NULL
        ALTER TABLE [Shifts] ADD [DeactivatedAtUtc] datetime2 NULL;

    IF COL_LENGTH(N'[Shifts]', N'DeactivatedByUserId') IS NULL
        ALTER TABLE [Shifts] ADD [DeactivatedByUserId] uniqueidentifier NULL;
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Shifts]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'[Shifts]', N'DeactivatedByUserId') IS NOT NULL
        ALTER TABLE [Shifts] DROP COLUMN [DeactivatedByUserId];

    IF COL_LENGTH(N'[Shifts]', N'DeactivatedAtUtc') IS NOT NULL
        ALTER TABLE [Shifts] DROP COLUMN [DeactivatedAtUtc];

    IF COL_LENGTH(N'[Shifts]', N'DeactivationReason') IS NOT NULL
        ALTER TABLE [Shifts] DROP COLUMN [DeactivationReason];
END
");
        }
    }
}
