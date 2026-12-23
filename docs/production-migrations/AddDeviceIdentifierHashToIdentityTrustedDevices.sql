-- Additive, idempotent script for:
-- 20261223200451_AddDeviceIdentifierHashToIdentityTrustedDevices
-- Adds the cryptographic device columns that the Identity EF Core model expects.
-- No table or device record is dropped or deleted.

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF COL_LENGTH(N'dbo.IdentityTrustedDevices', N'DeviceIdentifierHash') IS NULL
BEGIN
    ALTER TABLE [IdentityTrustedDevices] ADD [DeviceIdentifierHash] nvarchar(64) NULL;
END;

IF COL_LENGTH(N'dbo.DeviceChallenges', N'TrustedDeviceId') IS NOT NULL
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DeviceChallenges]') AND [c].[name] = N'TrustedDeviceId');

    IF @var IS NOT NULL EXEC(N'ALTER TABLE [DeviceChallenges] DROP CONSTRAINT ' + @var + ';');

    IF EXISTS (
        SELECT 1 FROM sys.columns
        WHERE object_id = OBJECT_ID(N'[DeviceChallenges]') AND name = N'TrustedDeviceId' AND is_nullable = 0
    )
    BEGIN
        ALTER TABLE [DeviceChallenges] ALTER COLUMN [TrustedDeviceId] uniqueidentifier NULL;
    END;
END;

IF COL_LENGTH(N'dbo.DeviceChallenges', N'DeviceIdentifierHash') IS NULL
BEGIN
    ALTER TABLE [DeviceChallenges] ADD [DeviceIdentifierHash] nvarchar(64) NULL;
END;

IF COL_LENGTH(N'dbo.DeviceChallenges', N'RegistrationDeviceName') IS NULL
BEGIN
    ALTER TABLE [DeviceChallenges] ADD [RegistrationDeviceName] nvarchar(100) NULL;
END;

IF COL_LENGTH(N'dbo.DeviceChallenges', N'RegistrationKeyAlgorithm') IS NULL
BEGIN
    ALTER TABLE [DeviceChallenges] ADD [RegistrationKeyAlgorithm] nvarchar(50) NULL;
END;

IF COL_LENGTH(N'dbo.DeviceChallenges', N'RegistrationPlatform') IS NULL
BEGIN
    ALTER TABLE [DeviceChallenges] ADD [RegistrationPlatform] nvarchar(20) NULL;
END;

IF COL_LENGTH(N'dbo.DeviceChallenges', N'RegistrationPublicKey') IS NULL
BEGIN
    ALTER TABLE [DeviceChallenges] ADD [RegistrationPublicKey] nvarchar(2048) NULL;
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_IdentityTrustedDevices_DeviceIdentifierHash'
      AND object_id = OBJECT_ID(N'[IdentityTrustedDevices]')
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdentityTrustedDevices_DeviceIdentifierHash]
        ON [IdentityTrustedDevices] ([DeviceIdentifierHash])
        WHERE [DeviceIdentifierHash] IS NOT NULL AND [Status] = 'Active' AND [IsDeleted] = 0;
END;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_DeviceChallenges_DeviceIdentifierHash'
      AND object_id = OBJECT_ID(N'[DeviceChallenges]')
)
BEGIN
    CREATE INDEX [IX_DeviceChallenges_DeviceIdentifierHash]
        ON [DeviceChallenges] ([DeviceIdentifierHash])
        WHERE [DeviceIdentifierHash] IS NOT NULL;
END;

IF NOT EXISTS (
    SELECT 1 FROM [__EFMigrationsHistory_Identity]
    WHERE [MigrationId] = N'20261223200451_AddDeviceIdentifierHashToIdentityTrustedDevices'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory_Identity] ([MigrationId], [ProductVersion])
    VALUES (N'20261223200451_AddDeviceIdentifierHashToIdentityTrustedDevices', N'10.0.15');
END;

COMMIT TRANSACTION;
GO
