BEGIN TRANSACTION;
ALTER TABLE [DeviceReplacementRequests] ADD [NewDeviceIdentifierHash] nvarchar(max) NULL;

ALTER TABLE [DeviceReplacementRequests] ADD [NewDeviceKeyAlgorithm] nvarchar(max) NULL;

ALTER TABLE [DeviceReplacementRequests] ADD [NewDeviceName] nvarchar(max) NULL;

ALTER TABLE [DeviceReplacementRequests] ADD [NewDevicePlatform] nvarchar(max) NULL;

ALTER TABLE [DeviceReplacementRequests] ADD [NewDevicePublicKey] nvarchar(max) NULL;

ALTER TABLE [DeviceReplacementRequests] ADD [NewDevicePublicKeyThumbprint] nvarchar(max) NULL;

INSERT INTO [__EFMigrationsHistory_Organization] ([MigrationId], [ProductVersion])
VALUES (N'20261223185752_AddDeviceReplacementCryptographicFields', N'10.0.15');

COMMIT;
GO

