using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <summary>
    /// Bounds the center (branch) identity columns and enforces uniqueness inside
    /// each organization for live centers.
    /// Every step is guarded: a database that already holds longer or duplicate
    /// legacy values must not fail, it only skips the step and says so in the log.
    /// </summary>
    [DbContext(typeof(OrganizationDbContext))]
    [Migration("20261212120000_AddBranchUniqueIndexes")]
    public partial class AddBranchUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Branches]', N'U') IS NOT NULL
BEGIN
    -- SQL Server index keys are limited to 900 bytes, so an nvarchar(max) column
    -- cannot carry a unique index. Each column is only shrunk when the stored
    -- values already fit (DATALENGTH counts bytes: 2 per nvarchar character).
    IF EXISTS (SELECT 1 FROM [Branches] WHERE DATALENGTH([Name]) > 300)
    BEGIN
        PRINT N'[Branches].[Name] left as nvarchar(max): existing values exceed 150 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Branches] ALTER COLUMN [Name] nvarchar(150) NOT NULL;
    END

    IF EXISTS (SELECT 1 FROM [Branches] WHERE DATALENGTH([Code]) > 100)
    BEGIN
        PRINT N'[Branches].[Code] left as nvarchar(max): existing values exceed 50 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Branches] ALTER COLUMN [Code] nvarchar(50) NOT NULL;
    END

    IF EXISTS (SELECT 1 FROM [Branches] WHERE DATALENGTH([Phone]) > 40)
    BEGIN
        PRINT N'[Branches].[Phone] left as nvarchar(max): existing values exceed 20 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Branches] ALTER COLUMN [Phone] nvarchar(20) NULL;
    END

    IF EXISTS (SELECT 1 FROM [Branches] WHERE DATALENGTH([Email]) > 508)
    BEGIN
        PRINT N'[Branches].[Email] left as nvarchar(max): existing values exceed 254 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Branches] ALTER COLUMN [Email] nvarchar(254) NULL;
    END

    -- Soft-deleted centers keep their identity values for audit, so the unique
    -- indexes only cover live rows. A legacy duplicate would make the index
    -- creation fail, so each index is only attempted when the data is clean.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Branches_OrganizationId_Name' AND object_id = OBJECT_ID(N'[Branches]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Branches]') AND name = N'Name' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Branches] WHERE [IsDeleted] = 0 GROUP BY [OrganizationId], [Name] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Branches_OrganizationId_Name] ON [Branches]([OrganizationId], [Name]) WHERE [IsDeleted] = 0;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Branches_OrganizationId_Code' AND object_id = OBJECT_ID(N'[Branches]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Branches]') AND name = N'Code' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Branches] WHERE [IsDeleted] = 0 GROUP BY [OrganizationId], [Code] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Branches_OrganizationId_Code] ON [Branches]([OrganizationId], [Code]) WHERE [IsDeleted] = 0;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Branches_OrganizationId_Email' AND object_id = OBJECT_ID(N'[Branches]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Branches]') AND name = N'Email' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Branches] WHERE [Email] IS NOT NULL AND [IsDeleted] = 0 GROUP BY [OrganizationId], [Email] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Branches_OrganizationId_Email] ON [Branches]([OrganizationId], [Email]) WHERE [Email] IS NOT NULL AND [IsDeleted] = 0;
    END
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Branches]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Branches_OrganizationId_Email' AND object_id = OBJECT_ID(N'[Branches]'))
        DROP INDEX [IX_Branches_OrganizationId_Email] ON [Branches];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Branches_OrganizationId_Code' AND object_id = OBJECT_ID(N'[Branches]'))
        DROP INDEX [IX_Branches_OrganizationId_Code] ON [Branches];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Branches_OrganizationId_Name' AND object_id = OBJECT_ID(N'[Branches]'))
        DROP INDEX [IX_Branches_OrganizationId_Name] ON [Branches];

    ALTER TABLE [Branches] ALTER COLUMN [Email] nvarchar(max) NULL;
    ALTER TABLE [Branches] ALTER COLUMN [Phone] nvarchar(max) NULL;
    ALTER TABLE [Branches] ALTER COLUMN [Code] nvarchar(max) NOT NULL;
    ALTER TABLE [Branches] ALTER COLUMN [Name] nvarchar(max) NOT NULL;
END
");
        }
    }
}
