using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <summary>
    /// Enforces employee identity uniqueness in the database so a concurrent
    /// registration cannot slip past the application-level duplicate checks.
    /// Every step is guarded: an existing deployment that holds longer or duplicate
    /// legacy values must not fail, it only skips the step and says so in the log.
    /// </summary>
    [DbContext(typeof(OrganizationDbContext))]
    [Migration("20261202093000_AddEmployeeIdentityUniqueness")]
    public partial class AddEmployeeIdentityUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Employees]', N'U') IS NOT NULL
BEGIN
    -- Bound column lengths: SQL Server index keys are limited to 900 bytes, so an
    -- nvarchar(max) column cannot carry a unique index. Shrinking a column would fail
    -- with a truncation error when legacy values are longer than the new limit, so the
    -- data is checked first (DATALENGTH counts bytes: 2 per nvarchar character).
    IF EXISTS (SELECT 1 FROM [Employees] WHERE DATALENGTH([PersonnelCode]) > 100)
    BEGIN
        PRINT N'[Employees].[PersonnelCode] left as nvarchar(max): existing values exceed 50 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Employees] ALTER COLUMN [PersonnelCode] nvarchar(50) NOT NULL;
    END

    IF EXISTS (SELECT 1 FROM [Employees] WHERE DATALENGTH([NationalCode]) > 40)
    BEGIN
        PRINT N'[Employees].[NationalCode] left as nvarchar(max): existing values exceed 20 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Employees] ALTER COLUMN [NationalCode] nvarchar(20) NOT NULL;
    END

    -- Soft-deleted rows keep their identity values for audit, so the unique indexes
    -- only cover live rows. A legacy duplicate among live rows would make the index
    -- creation fail, so it is only attempted when the data is already clean.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employees_NationalCode' AND object_id = OBJECT_ID(N'[Employees]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Employees]') AND name = N'NationalCode' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Employees] WHERE [IsDeleted] = 0 GROUP BY [NationalCode] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Employees_NationalCode] ON [Employees]([NationalCode]) WHERE [IsDeleted] = 0;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employees_OrganizationId_PersonnelCode' AND object_id = OBJECT_ID(N'[Employees]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Employees]') AND name = N'PersonnelCode' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Employees] WHERE [IsDeleted] = 0 GROUP BY [OrganizationId], [PersonnelCode] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Employees_OrganizationId_PersonnelCode] ON [Employees]([OrganizationId], [PersonnelCode]) WHERE [IsDeleted] = 0;
    END
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Employees]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employees_OrganizationId_PersonnelCode' AND object_id = OBJECT_ID(N'[Employees]'))
        DROP INDEX [IX_Employees_OrganizationId_PersonnelCode] ON [Employees];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Employees_NationalCode' AND object_id = OBJECT_ID(N'[Employees]'))
        DROP INDEX [IX_Employees_NationalCode] ON [Employees];

    ALTER TABLE [Employees] ALTER COLUMN [PersonnelCode] nvarchar(max) NOT NULL;
    ALTER TABLE [Employees] ALTER COLUMN [NationalCode] nvarchar(max) NOT NULL;
END
");
        }
    }
}
