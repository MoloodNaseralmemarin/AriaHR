using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Attendance.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceProductionCompatibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF COL_LENGTH('AttendanceRecords','EffectiveCheckInTimeUtc') IS NULL
    ALTER TABLE AttendanceRecords ADD EffectiveCheckInTimeUtc datetime2 NULL;

IF COL_LENGTH('AttendanceRecords','EffectiveCheckOutTimeUtc') IS NULL
    ALTER TABLE AttendanceRecords ADD EffectiveCheckOutTimeUtc datetime2 NULL;

IF COL_LENGTH('AttendanceRecords','DeviceValidated') IS NULL
    ALTER TABLE AttendanceRecords ADD DeviceValidated bit NULL;

IF COL_LENGTH('AttendanceRecords','IsIncomplete') IS NULL
    ALTER TABLE AttendanceRecords ADD IsIncomplete bit NOT NULL CONSTRAINT DF_AttendanceRecords_IsIncomplete DEFAULT 0;

IF COL_LENGTH('AttendanceRecords','IncompleteReason') IS NULL
    ALTER TABLE AttendanceRecords ADD IncompleteReason nvarchar(max) NULL;

IF COL_LENGTH('AttendanceRecords','ManualCorrectionApplied') IS NULL
    ALTER TABLE AttendanceRecords ADD ManualCorrectionApplied bit NOT NULL CONSTRAINT DF_AttendanceRecords_ManualCorrectionApplied DEFAULT 0;

IF COL_LENGTH('AttendanceRecords','CheckInCorrectionRequestId') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckInCorrectionRequestId uniqueidentifier NULL;

IF COL_LENGTH('AttendanceRecords','CheckOutCorrectionRequestId') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckOutCorrectionRequestId uniqueidentifier NULL;

IF COL_LENGTH('AttendanceRecords','RecordSource') IS NULL
    ALTER TABLE AttendanceRecords ADD RecordSource nvarchar(max) NULL;

IF COL_LENGTH('AttendanceRecords','TrustedDeviceId') IS NULL
    ALTER TABLE AttendanceRecords ADD TrustedDeviceId uniqueidentifier NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_DedupeKey' AND object_id = OBJECT_ID('AttendanceRecords'))
    PRINT 'IX_AttendanceRecords_DedupeKey not applicable';

IF OBJECT_ID('AttendanceReminderDispatches','U') IS NULL
BEGIN
    CREATE TABLE AttendanceReminderDispatches (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        EmployeeId uniqueidentifier NOT NULL,
        ShiftId uniqueidentifier NOT NULL,
        ShiftAssignmentId uniqueidentifier NOT NULL,
        AttendanceDate date NOT NULL,
        Stage int NOT NULL,
        DueAtUtc datetime2 NOT NULL,
        Status int NOT NULL,
        SentAtUtc datetime2 NULL,
        Attempts int NOT NULL,
        LastError nvarchar(max) NULL,
        DedupeKey nvarchar(200) NOT NULL,
        NotificationId uniqueidentifier NULL,
        DeliveryChannel nvarchar(20) NULL,
        SmsProviderReference nvarchar(200) NULL,
        SmsStatus nvarchar(50) NULL,
        EventType int NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_AttendanceReminderDispatches PRIMARY KEY (Id)
    );
END

IF OBJECT_ID('AttendanceReminderDispatches','U') IS NOT NULL
BEGIN
    IF COL_LENGTH('AttendanceReminderDispatches','Status') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD Status int NOT NULL CONSTRAINT DF_AttendanceReminderDispatches_Status DEFAULT 1;
    IF COL_LENGTH('AttendanceReminderDispatches','DueAtUtc') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD DueAtUtc datetime2 NOT NULL CONSTRAINT DF_AttendanceReminderDispatches_DueAtUtc DEFAULT '1900-01-01';
    IF COL_LENGTH('AttendanceReminderDispatches','SentAtUtc') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD SentAtUtc datetime2 NULL;
    IF COL_LENGTH('AttendanceReminderDispatches','Attempts') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD Attempts int NOT NULL CONSTRAINT DF_AttendanceReminderDispatches_Attempts DEFAULT 0;
    IF COL_LENGTH('AttendanceReminderDispatches','LastError') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD LastError nvarchar(max) NULL;
    IF COL_LENGTH('AttendanceReminderDispatches','DedupeKey') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD DedupeKey nvarchar(200) NOT NULL CONSTRAINT DF_AttendanceReminderDispatches_DedupeKey DEFAULT '';
    IF COL_LENGTH('AttendanceReminderDispatches','NotificationId') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD NotificationId uniqueidentifier NULL;
    IF COL_LENGTH('AttendanceReminderDispatches','DeliveryChannel') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD DeliveryChannel nvarchar(20) NULL;
    IF COL_LENGTH('AttendanceReminderDispatches','SmsProviderReference') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD SmsProviderReference nvarchar(200) NULL;
    IF COL_LENGTH('AttendanceReminderDispatches','SmsStatus') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD SmsStatus nvarchar(50) NULL;
    IF COL_LENGTH('AttendanceReminderDispatches','EventType') IS NULL
        ALTER TABLE AttendanceReminderDispatches ADD EventType int NOT NULL CONSTRAINT DF_AttendanceReminderDispatches_EventType DEFAULT 0;
END

IF OBJECT_ID('AttendanceReminderDispatches','U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceReminderDispatches_DedupeKey' AND object_id = OBJECT_ID('AttendanceReminderDispatches'))
    CREATE UNIQUE INDEX IX_AttendanceReminderDispatches_DedupeKey ON AttendanceReminderDispatches(DedupeKey);

IF OBJECT_ID('AttendanceReminderDispatches','U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceReminderDispatches_Status_DueAtUtc' AND object_id = OBJECT_ID('AttendanceReminderDispatches'))
    CREATE INDEX IX_AttendanceReminderDispatches_Status_DueAtUtc ON AttendanceReminderDispatches(Status, DueAtUtc);

IF OBJECT_ID('AttendanceCorrectionRequests','U') IS NOT NULL
   AND OBJECT_ID('AttendanceRecords','U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_AttendanceRecords_CheckInCorrectionRequest')
BEGIN
    ALTER TABLE AttendanceRecords WITH NOCHECK ADD CONSTRAINT FK_AttendanceRecords_CheckInCorrectionRequest
        FOREIGN KEY (CheckInCorrectionRequestId) REFERENCES AttendanceCorrectionRequests(Id);
END

IF OBJECT_ID('AttendanceCorrectionRequests','U') IS NOT NULL
   AND OBJECT_ID('AttendanceRecords','U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_AttendanceRecords_CheckOutCorrectionRequest')
BEGIN
    ALTER TABLE AttendanceRecords WITH NOCHECK ADD CONSTRAINT FK_AttendanceRecords_CheckOutCorrectionRequest
        FOREIGN KEY (CheckOutCorrectionRequestId) REFERENCES AttendanceCorrectionRequests(Id);
END
");

            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_EmployeeId_OpenCheckIn' AND object_id = OBJECT_ID('AttendanceRecords'))
    PRINT 'Filtered unique open check-in index is managed by EF Core migration baseline.';
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Forward-only migration: no destructive rollback.
        }
    }
}