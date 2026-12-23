using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Organization.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceReplacementCryptographicFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NewDeviceIdentifierHash",
                table: "DeviceReplacementRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NewDeviceKeyAlgorithm",
                table: "DeviceReplacementRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NewDeviceName",
                table: "DeviceReplacementRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NewDevicePlatform",
                table: "DeviceReplacementRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NewDevicePublicKey",
                table: "DeviceReplacementRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NewDevicePublicKeyThumbprint",
                table: "DeviceReplacementRequests",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NewDeviceIdentifierHash",
                table: "DeviceReplacementRequests");

            migrationBuilder.DropColumn(
                name: "NewDeviceKeyAlgorithm",
                table: "DeviceReplacementRequests");

            migrationBuilder.DropColumn(
                name: "NewDeviceName",
                table: "DeviceReplacementRequests");

            migrationBuilder.DropColumn(
                name: "NewDevicePlatform",
                table: "DeviceReplacementRequests");

            migrationBuilder.DropColumn(
                name: "NewDevicePublicKey",
                table: "DeviceReplacementRequests");

            migrationBuilder.DropColumn(
                name: "NewDevicePublicKeyThumbprint",
                table: "DeviceReplacementRequests");
        }
    }
}
