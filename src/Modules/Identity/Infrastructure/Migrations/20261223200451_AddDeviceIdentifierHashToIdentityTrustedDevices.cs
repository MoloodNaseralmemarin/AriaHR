using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Identity.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceIdentifierHashToIdentityTrustedDevices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeviceIdentifierHash",
                table: "IdentityTrustedDevices",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "TrustedDeviceId",
                table: "DeviceChallenges",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<string>(
                name: "DeviceIdentifierHash",
                table: "DeviceChallenges",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegistrationDeviceName",
                table: "DeviceChallenges",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegistrationKeyAlgorithm",
                table: "DeviceChallenges",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegistrationPlatform",
                table: "DeviceChallenges",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegistrationPublicKey",
                table: "DeviceChallenges",
                type: "nvarchar(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdentityTrustedDevices_DeviceIdentifierHash",
                table: "IdentityTrustedDevices",
                column: "DeviceIdentifierHash",
                unique: true,
                filter: "[DeviceIdentifierHash] IS NOT NULL AND [Status] = 'Active' AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceChallenges_DeviceIdentifierHash",
                table: "DeviceChallenges",
                column: "DeviceIdentifierHash",
                filter: "[DeviceIdentifierHash] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_IdentityTrustedDevices_DeviceIdentifierHash",
                table: "IdentityTrustedDevices");

            migrationBuilder.DropIndex(
                name: "IX_DeviceChallenges_DeviceIdentifierHash",
                table: "DeviceChallenges");

            migrationBuilder.DropColumn(
                name: "DeviceIdentifierHash",
                table: "IdentityTrustedDevices");

            migrationBuilder.DropColumn(
                name: "DeviceIdentifierHash",
                table: "DeviceChallenges");

            migrationBuilder.DropColumn(
                name: "RegistrationDeviceName",
                table: "DeviceChallenges");

            migrationBuilder.DropColumn(
                name: "RegistrationKeyAlgorithm",
                table: "DeviceChallenges");

            migrationBuilder.DropColumn(
                name: "RegistrationPlatform",
                table: "DeviceChallenges");

            migrationBuilder.DropColumn(
                name: "RegistrationPublicKey",
                table: "DeviceChallenges");

            migrationBuilder.AlterColumn<Guid>(
                name: "TrustedDeviceId",
                table: "DeviceChallenges",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }
    }
}
