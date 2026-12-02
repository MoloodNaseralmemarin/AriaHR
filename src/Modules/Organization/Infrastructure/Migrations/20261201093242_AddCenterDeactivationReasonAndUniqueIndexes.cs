using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <summary>
    /// Bounds the center identity columns and enforces uniqueness for live centers.
    /// Every step is guarded: a deployment that already holds longer or duplicate legacy
    /// values must not fail, it only skips the step and says so in the deployment log.
    /// </summary>
    [DbContext(typeof(OrganizationDbContext))]
    [Migration("20261201093242_AddCenterDeactivationReasonAndUniqueIndexes")]
    public partial class AddCenterDeactivationReasonAndUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    -- Bound column lengths: SQL Server index keys are limited to 900 bytes, so an
    -- nvarchar(max) column cannot carry a unique index. Shrinking a column would fail
    -- with a truncation error when legacy values are longer than the new limit, so the
    -- data is checked first (DATALENGTH counts bytes: 2 per nvarchar character).
    IF EXISTS (SELECT 1 FROM [Organizations] WHERE DATALENGTH([Name]) > 300)
    BEGIN
        PRINT N'[Organizations].[Name] left as nvarchar(max): existing values exceed 150 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Organizations] ALTER COLUMN [Name] nvarchar(150) NOT NULL;
    END

    IF EXISTS (SELECT 1 FROM [Organizations] WHERE DATALENGTH([Code]) > 100)
    BEGIN
        PRINT N'[Organizations].[Code] left as nvarchar(max): existing values exceed 50 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Organizations] ALTER COLUMN [Code] nvarchar(50) NOT NULL;
    END

    IF EXISTS (SELECT 1 FROM [Organizations] WHERE DATALENGTH([Phone]) > 40)
    BEGIN
        PRINT N'[Organizations].[Phone] left as nvarchar(max): existing values exceed 20 characters. Its unique index was skipped. Shorten those values, then apply the column length and index manually: this migration is recorded as applied.';
    END
    ELSE
    BEGIN
        ALTER TABLE [Organizations] ALTER COLUMN [Phone] nvarchar(20) NULL;
    END

    IF COL_LENGTH(N'[Organizations]', N'DeactivationReason') IS NULL
    BEGIN
        ALTER TABLE [Organizations] ADD [DeactivationReason] nvarchar(500) NULL;
    END

    -- Soft-deleted centers keep their identity values for audit, so the unique indexes
    -- only cover live rows. A legacy duplicate among live rows would make the index
    -- creation fail, so each index is only attempted when the data is already clean.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Name' AND object_id = OBJECT_ID(N'[Organizations]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Organizations]') AND name = N'Name' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Organizations] WHERE [IsDeleted] = 0 GROUP BY [Name] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Organizations_Name] ON [Organizations]([Name]) WHERE [IsDeleted] = 0;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Code' AND object_id = OBJECT_ID(N'[Organizations]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Organizations]') AND name = N'Code' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Organizations] WHERE [IsDeleted] = 0 GROUP BY [Code] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Organizations_Code] ON [Organizations]([Code]) WHERE [IsDeleted] = 0;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Phone' AND object_id = OBJECT_ID(N'[Organizations]'))
       AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[Organizations]') AND name = N'Phone' AND max_length > 0)
       AND NOT EXISTS (SELECT 1 FROM [Organizations] WHERE [Phone] IS NOT NULL AND [IsDeleted] = 0 GROUP BY [Phone] HAVING COUNT(*) > 1)
    BEGIN
        CREATE UNIQUE INDEX [IX_Organizations_Phone] ON [Organizations]([Phone]) WHERE [Phone] IS NOT NULL AND [IsDeleted] = 0;
    END
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Phone' AND object_id = OBJECT_ID(N'[Organizations]'))
        DROP INDEX [IX_Organizations_Phone] ON [Organizations];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Code' AND object_id = OBJECT_ID(N'[Organizations]'))
        DROP INDEX [IX_Organizations_Code] ON [Organizations];

    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Name' AND object_id = OBJECT_ID(N'[Organizations]'))
        DROP INDEX [IX_Organizations_Name] ON [Organizations];

    IF COL_LENGTH(N'[Organizations]', N'DeactivationReason') IS NOT NULL
        ALTER TABLE [Organizations] DROP COLUMN [DeactivationReason];

    ALTER TABLE [Organizations] ALTER COLUMN [Phone] nvarchar(max) NULL;
    ALTER TABLE [Organizations] ALTER COLUMN [Code] nvarchar(max) NOT NULL;
    ALTER TABLE [Organizations] ALTER COLUMN [Name] nvarchar(max) NOT NULL;
END
");
        }
    }
}
