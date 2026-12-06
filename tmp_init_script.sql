BEGIN TRANSACTION;
INSERT INTO [__EFMigrationsHistory_Attendance] ([MigrationId], [ProductVersion])
VALUES (N'20261205142627_AddUniqueOpenCheckInIndex', N'11.0.0');

COMMIT;
GO

