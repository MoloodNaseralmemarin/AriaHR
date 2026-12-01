using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCenterDeactivationReasonAndUniqueIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Organizations]', N'U') IS NOT NULL
BEGIN
    -- Bound column lengths are required for unique indexes (SQL Server index key max 900 bytes).
    ALTER TABLE [Organizations] ALTER COLUMN [Name] nvarchar(150) NOT NULL;
    ALTER TABLE [Organizations] ALTER COLUMN [Code] nvarchar(50) NOT NULL;
    ALTER TABLE [Organizations] ALTER COLUMN [Phone] nvarchar(20) NULL;

    IF COL_LENGTH(N'[Organizations]', N'DeactivationReason') IS NULL
    BEGIN
        ALTER TABLE [Organizations] ADD [DeactivationReason] nvarchar(500) NULL;
    END

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Name' AND object_id = OBJECT_ID(N'[Organizations]'))
        CREATE UNIQUE INDEX [IX_Organizations_Name] ON [Organizations]([Name]) WHERE [IsDeleted] = 0;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Code' AND object_id = OBJECT_ID(N'[Organizations]'))
        CREATE UNIQUE INDEX [IX_Organizations_Code] ON [Organizations]([Code]) WHERE [IsDeleted] = 0;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Organizations_Phone' AND object_id = OBJECT_ID(N'[Organizations]'))
        CREATE UNIQUE INDEX [IX_Organizations_Phone] ON [Organizations]([Phone]) WHERE [Phone] IS NOT NULL AND [IsDeleted] = 0;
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
END
");
        }
    }
}
