using AriaHR.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Identity.Infrastructure.Migrations
{
    /// <summary>
    /// Keeps an email unique among live users only. Employee deletion soft-deletes
    /// the user but retains the address for audit, so the account of a new employee
    /// must be able to reuse an address that belonged to a removed employee.
    /// </summary>
    [DbContext(typeof(IdentityDbContext))]
    [Migration("20261202093500_FilterDeletedUserEmailUniqueness")]
    public partial class FilterDeletedUserEmailUniqueness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Users]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Users_Email' AND object_id = OBJECT_ID(N'[Users]'))
        DROP INDEX [IX_Users_Email] ON [Users];

    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users]([Email]) WHERE [Email] IS NOT NULL AND [IsDeleted] = 0;
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Users]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Users_Email' AND object_id = OBJECT_ID(N'[Users]'))
        DROP INDEX [IX_Users_Email] ON [Users];

    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users]([Email]) WHERE [Email] IS NOT NULL;
END
");
        }
    }
}
