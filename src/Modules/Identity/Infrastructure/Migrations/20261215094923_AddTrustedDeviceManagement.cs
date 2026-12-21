using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Identity.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddTrustedDeviceManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TrustedDeviceId",
                table: "RefreshTokens",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "IdentityTrustedDevices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Platform = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DeviceName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    OsVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AppVersion = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    PublicKey = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    KeyAlgorithm = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PublicKeyThumbprint = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    AttestationType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AttestationVerifiedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ActivatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActivatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeactivatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeactivatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeactivationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReplacedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplacedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReplacementReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReplacedByDeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RevocationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastSeenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdentityTrustedDevices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IdentityTrustedDevices_IdentityTrustedDevices_ReplacedByDeviceId",
                        column: x => x.ReplacedByDeviceId,
                        principalTable: "IdentityTrustedDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IdentityTrustedDevices_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeviceChallenges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrustedDeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NonceHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Purpose = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConsumedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceChallenges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceChallenges_IdentityTrustedDevices_TrustedDeviceId",
                        column: x => x.TrustedDeviceId,
                        principalTable: "IdentityTrustedDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TrustedDeviceHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TrustedDeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ToStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ActorRole = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RelatedDeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Metadata = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrustedDeviceHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrustedDeviceHistories_IdentityTrustedDevices_TrustedDeviceId",
                        column: x => x.TrustedDeviceId,
                        principalTable: "IdentityTrustedDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TrustedDeviceId",
                table: "RefreshTokens",
                column: "TrustedDeviceId",
                filter: "[TrustedDeviceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceChallenges_ExpiresAtUtc",
                table: "DeviceChallenges",
                column: "ExpiresAtUtc",
                filter: "[ConsumedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceChallenges_NonceHash",
                table: "DeviceChallenges",
                column: "NonceHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceChallenges_TrustedDeviceId_ExpiresAtUtc",
                table: "DeviceChallenges",
                columns: new[] { "TrustedDeviceId", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TrustedDeviceHistories_OrganizationId_EmployeeId_CreatedAtUtc",
                table: "TrustedDeviceHistories",
                columns: new[] { "OrganizationId", "EmployeeId", "CreatedAtUtc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_TrustedDeviceHistories_TrustedDeviceId_CreatedAtUtc",
                table: "TrustedDeviceHistories",
                columns: new[] { "TrustedDeviceId", "CreatedAtUtc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityTrustedDevices_OrganizationId_EmployeeId",
                table: "IdentityTrustedDevices",
                columns: new[] { "OrganizationId", "EmployeeId" },
                unique: true,
                filter: "[Status] = 'Active' AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityTrustedDevices_OrganizationId_EmployeeId_Status",
                table: "IdentityTrustedDevices",
                columns: new[] { "OrganizationId", "EmployeeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityTrustedDevices_OrganizationId_Status",
                table: "IdentityTrustedDevices",
                columns: new[] { "OrganizationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_IdentityTrustedDevices_PublicKeyThumbprint",
                table: "IdentityTrustedDevices",
                column: "PublicKeyThumbprint",
                unique: true,
                filter: "[Status] = 'Active' AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityTrustedDevices_ReplacedByDeviceId",
                table: "IdentityTrustedDevices",
                column: "ReplacedByDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_IdentityTrustedDevices_UserId",
                table: "IdentityTrustedDevices",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_RefreshTokens_IdentityTrustedDevices_TrustedDeviceId",
                table: "RefreshTokens",
                column: "TrustedDeviceId",
                principalTable: "IdentityTrustedDevices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RefreshTokens_IdentityTrustedDevices_TrustedDeviceId",
                table: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "DeviceChallenges");

            migrationBuilder.DropTable(
                name: "TrustedDeviceHistories");

            migrationBuilder.DropTable(
                name: "IdentityTrustedDevices");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TrustedDeviceId",
                table: "RefreshTokens");

            migrationBuilder.DropColumn(
                name: "TrustedDeviceId",
                table: "RefreshTokens");
        }
    }
}
