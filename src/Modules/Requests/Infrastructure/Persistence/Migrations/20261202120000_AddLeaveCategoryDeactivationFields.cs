using AriaHR.Modules.Requests.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Requests.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(RequestsDbContext))]
    [Migration("20261202120000_AddLeaveCategoryDeactivationFields")]
    public partial class AddLeaveCategoryDeactivationFields : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[LeaveCategories]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'[LeaveCategories]', N'DeactivationReason') IS NULL
        ALTER TABLE [LeaveCategories] ADD [DeactivationReason] nvarchar(max) NULL;

    IF COL_LENGTH(N'[LeaveCategories]', N'DeactivatedAtUtc') IS NULL
        ALTER TABLE [LeaveCategories] ADD [DeactivatedAtUtc] datetime2 NULL;

    IF COL_LENGTH(N'[LeaveCategories]', N'DeactivatedByUserId') IS NULL
        ALTER TABLE [LeaveCategories] ADD [DeactivatedByUserId] uniqueidentifier NULL;
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[LeaveCategories]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'[LeaveCategories]', N'DeactivatedByUserId') IS NOT NULL
        ALTER TABLE [LeaveCategories] DROP COLUMN [DeactivatedByUserId];

    IF COL_LENGTH(N'[LeaveCategories]', N'DeactivatedAtUtc') IS NOT NULL
        ALTER TABLE [LeaveCategories] DROP COLUMN [DeactivatedAtUtc];

    IF COL_LENGTH(N'[LeaveCategories]', N'DeactivationReason') IS NOT NULL
        ALTER TABLE [LeaveCategories] DROP COLUMN [DeactivationReason];
END
");
        }
    }
}
