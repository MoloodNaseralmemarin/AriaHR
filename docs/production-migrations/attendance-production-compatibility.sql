SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

-- =====================================================================
-- AriaHR Attendance module production compatibility script.
-- Additive and idempotent: safe to run on an old production database,
-- on a fresh database, and more than once.
-- Forward-only: no table, column or index is dropped.
-- =====================================================================

-- ---------------------------------------------------------------------
-- 1. AttendanceRecords: create if absent, then add any missing columns.
-- ---------------------------------------------------------------------
IF OBJECT_ID('AttendanceRecords','U') IS NULL
BEGIN
    CREATE TABLE AttendanceRecords (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        EmployeeId uniqueidentifier NOT NULL,
        CheckInTime datetime2 NOT NULL,
        CheckOutTime datetime2 NULL,
        CheckInLatitude float NULL,
        CheckInLongitude float NULL,
        CheckOutLatitude float NULL,
        CheckOutLongitude float NULL,
        CheckInAccuracy float NULL,
        CheckOutAccuracy float NULL,
        CheckInDistanceInMeters float NULL,
        CheckOutDistanceInMeters float NULL,
        CheckInLocationTimestampUtc datetime2 NULL,
        CheckOutLocationTimestampUtc datetime2 NULL,
        CheckInIdempotencyKey nvarchar(100) NULL,
        CheckOutIdempotencyKey nvarchar(100) NULL,
        WorkLocationId uniqueidentifier NULL,
        QRCodeId uniqueidentifier NULL,
        TrustedDeviceId uniqueidentifier NULL,
        Method nvarchar(50) NOT NULL,
        Status nvarchar(50) NOT NULL,
        IsWithinGeofence bit NOT NULL,
        DeviceInfo nvarchar(500) NULL,
        IPAddress nvarchar(100) NULL,
        Notes nvarchar(1000) NULL,
        ApprovedBy uniqueidentifier NULL,
        ApprovedAt datetime2 NULL,
        DeviceValidated bit NULL,
        EffectiveCheckInTimeUtc datetime2 NULL,
        EffectiveCheckOutTimeUtc datetime2 NULL,
        IsIncomplete bit NOT NULL CONSTRAINT DF_AttendanceRecords_IsIncomplete DEFAULT 0,
        IncompleteReason nvarchar(max) NULL,
        ManualCorrectionApplied bit NOT NULL CONSTRAINT DF_AttendanceRecords_ManualCorrectionApplied DEFAULT 0,
        CheckInCorrectionRequestId uniqueidentifier NULL,
        CheckOutCorrectionRequestId uniqueidentifier NULL,
        RecordSource nvarchar(max) NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_AttendanceRecords PRIMARY KEY (Id)
    );
END

IF COL_LENGTH('AttendanceRecords','CheckInLatitude') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckInLatitude float NULL;
IF COL_LENGTH('AttendanceRecords','CheckInLongitude') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckInLongitude float NULL;
IF COL_LENGTH('AttendanceRecords','CheckOutLatitude') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckOutLatitude float NULL;
IF COL_LENGTH('AttendanceRecords','CheckOutLongitude') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckOutLongitude float NULL;
IF COL_LENGTH('AttendanceRecords','CheckInAccuracy') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckInAccuracy float NULL;
IF COL_LENGTH('AttendanceRecords','CheckOutAccuracy') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckOutAccuracy float NULL;
IF COL_LENGTH('AttendanceRecords','CheckInDistanceInMeters') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckInDistanceInMeters float NULL;
IF COL_LENGTH('AttendanceRecords','CheckOutDistanceInMeters') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckOutDistanceInMeters float NULL;
IF COL_LENGTH('AttendanceRecords','CheckInLocationTimestampUtc') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckInLocationTimestampUtc datetime2 NULL;
IF COL_LENGTH('AttendanceRecords','CheckOutLocationTimestampUtc') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckOutLocationTimestampUtc datetime2 NULL;
IF COL_LENGTH('AttendanceRecords','CheckInIdempotencyKey') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckInIdempotencyKey nvarchar(100) NULL;
IF COL_LENGTH('AttendanceRecords','CheckOutIdempotencyKey') IS NULL
    ALTER TABLE AttendanceRecords ADD CheckOutIdempotencyKey nvarchar(100) NULL;
IF COL_LENGTH('AttendanceRecords','WorkLocationId') IS NULL
    ALTER TABLE AttendanceRecords ADD WorkLocationId uniqueidentifier NULL;
IF COL_LENGTH('AttendanceRecords','QRCodeId') IS NULL
    ALTER TABLE AttendanceRecords ADD QRCodeId uniqueidentifier NULL;
IF COL_LENGTH('AttendanceRecords','TrustedDeviceId') IS NULL
    ALTER TABLE AttendanceRecords ADD TrustedDeviceId uniqueidentifier NULL;
IF COL_LENGTH('AttendanceRecords','DeviceInfo') IS NULL
    ALTER TABLE AttendanceRecords ADD DeviceInfo nvarchar(500) NULL;
IF COL_LENGTH('AttendanceRecords','IPAddress') IS NULL
    ALTER TABLE AttendanceRecords ADD IPAddress nvarchar(100) NULL;
IF COL_LENGTH('AttendanceRecords','Notes') IS NULL
    ALTER TABLE AttendanceRecords ADD Notes nvarchar(1000) NULL;
IF COL_LENGTH('AttendanceRecords','ApprovedBy') IS NULL
    ALTER TABLE AttendanceRecords ADD ApprovedBy uniqueidentifier NULL;
IF COL_LENGTH('AttendanceRecords','ApprovedAt') IS NULL
    ALTER TABLE AttendanceRecords ADD ApprovedAt datetime2 NULL;
IF COL_LENGTH('AttendanceRecords','DeviceValidated') IS NULL
    ALTER TABLE AttendanceRecords ADD DeviceValidated bit NULL;
IF COL_LENGTH('AttendanceRecords','EffectiveCheckInTimeUtc') IS NULL
    ALTER TABLE AttendanceRecords ADD EffectiveCheckInTimeUtc datetime2 NULL;
IF COL_LENGTH('AttendanceRecords','EffectiveCheckOutTimeUtc') IS NULL
    ALTER TABLE AttendanceRecords ADD EffectiveCheckOutTimeUtc datetime2 NULL;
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

-- ---------------------------------------------------------------------
-- 2. AttendanceCorrectionRequests
-- ---------------------------------------------------------------------
IF OBJECT_ID('AttendanceCorrectionRequests','U') IS NULL
BEGIN
    CREATE TABLE AttendanceCorrectionRequests (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        CenterId uniqueidentifier NOT NULL,
        EmployeeId uniqueidentifier NOT NULL,
        AttendanceRecordId uniqueidentifier NULL,
        AttendanceDate date NOT NULL,
        ShiftId uniqueidentifier NULL,
        CorrectionType nvarchar(64) NOT NULL,
        RequestedCheckInTimeUtc datetime2 NULL,
        RequestedCheckOutTimeUtc datetime2 NULL,
        Reason nvarchar(1000) NOT NULL,
        SubmittedAtUtc datetime2 NOT NULL,
        Status nvarchar(32) NOT NULL,
        ReviewerUserId uniqueidentifier NULL,
        ReviewedAtUtc datetime2 NULL,
        RejectionReason nvarchar(1000) NULL,
        ReviewerNotes nvarchar(1000) NULL,
        RequiresEscalation bit NOT NULL,
        IsManualCorrection bit NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_AttendanceCorrectionRequests PRIMARY KEY (Id)
    );
END

IF COL_LENGTH('AttendanceCorrectionRequests','ReviewerNotes') IS NULL
    ALTER TABLE AttendanceCorrectionRequests ADD ReviewerNotes nvarchar(1000) NULL;
IF COL_LENGTH('AttendanceCorrectionRequests','RequiresEscalation') IS NULL
    ALTER TABLE AttendanceCorrectionRequests ADD RequiresEscalation bit NOT NULL CONSTRAINT DF_AttendanceCorrectionRequests_RequiresEscalation DEFAULT 0;
IF COL_LENGTH('AttendanceCorrectionRequests','IsManualCorrection') IS NULL
    ALTER TABLE AttendanceCorrectionRequests ADD IsManualCorrection bit NOT NULL CONSTRAINT DF_AttendanceCorrectionRequests_IsManualCorrection DEFAULT 0;
IF COL_LENGTH('AttendanceCorrectionRequests','ReviewerUserId') IS NULL
    ALTER TABLE AttendanceCorrectionRequests ADD ReviewerUserId uniqueidentifier NULL;
IF COL_LENGTH('AttendanceCorrectionRequests','ReviewedAtUtc') IS NULL
    ALTER TABLE AttendanceCorrectionRequests ADD ReviewedAtUtc datetime2 NULL;
IF COL_LENGTH('AttendanceCorrectionRequests','RejectionReason') IS NULL
    ALTER TABLE AttendanceCorrectionRequests ADD RejectionReason nvarchar(1000) NULL;

-- ---------------------------------------------------------------------
-- 3. AttendanceCorrectionAudits
-- ---------------------------------------------------------------------
IF OBJECT_ID('AttendanceCorrectionAudits','U') IS NULL
BEGIN
    CREATE TABLE AttendanceCorrectionAudits (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        CorrectionRequestId uniqueidentifier NULL,
        AttendanceRecordId uniqueidentifier NULL,
        EmployeeId uniqueidentifier NOT NULL,
        ActorUserId uniqueidentifier NOT NULL,
        Action nvarchar(100) NOT NULL,
        Decision nvarchar(max) NULL,
        Reason nvarchar(max) NULL,
        CorrelationId nvarchar(max) NULL,
        OccurredAtUtc datetime2 NOT NULL,
        OriginalAttendanceJson nvarchar(max) NULL,
        OriginalCheckInTimeUtc datetime2 NULL,
        OriginalCheckOutTimeUtc datetime2 NULL,
        OriginalMethod nvarchar(max) NULL,
        OriginalDeviceInfo nvarchar(max) NULL,
        RequestedCheckInTimeUtc datetime2 NULL,
        RequestedCheckOutTimeUtc datetime2 NULL,
        EffectiveCheckInTimeUtc datetime2 NULL,
        EffectiveCheckOutTimeUtc datetime2 NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_AttendanceCorrectionAudits PRIMARY KEY (Id)
    );
END

-- ---------------------------------------------------------------------
-- 4. AttendanceIncompleteFlags
-- ---------------------------------------------------------------------
IF OBJECT_ID('AttendanceIncompleteFlags','U') IS NULL
BEGIN
    CREATE TABLE AttendanceIncompleteFlags (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        EmployeeId uniqueidentifier NOT NULL,
        AttendanceDate date NOT NULL,
        ShiftId uniqueidentifier NULL,
        AttendanceRecordId uniqueidentifier NULL,
        Reason int NOT NULL,
        Status nvarchar(50) NOT NULL,
        DetectedAtUtc datetime2 NOT NULL,
        ResolvedAtUtc datetime2 NULL,
        DedupeKey nvarchar(200) NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_AttendanceIncompleteFlags PRIMARY KEY (Id)
    );
END

-- ---------------------------------------------------------------------
-- 5. AttendanceReminderDeliveries
-- ---------------------------------------------------------------------
IF OBJECT_ID('AttendanceReminderDeliveries','U') IS NULL
BEGIN
    CREATE TABLE AttendanceReminderDeliveries (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        EmployeeId uniqueidentifier NOT NULL,
        ShiftId uniqueidentifier NULL,
        AttendanceDate date NOT NULL,
        ReminderKind nvarchar(32) NOT NULL,
        Stage int NOT NULL,
        ScheduledAtUtc datetime2 NOT NULL,
        DeliveredAtUtc datetime2 NULL,
        Cancelled bit NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_AttendanceReminderDeliveries PRIMARY KEY (Id)
    );
END

IF COL_LENGTH('AttendanceReminderDeliveries','Cancelled') IS NULL
    ALTER TABLE AttendanceReminderDeliveries ADD Cancelled bit NOT NULL CONSTRAINT DF_AttendanceReminderDeliveries_Cancelled DEFAULT 0;

-- ---------------------------------------------------------------------
-- 6. AttendanceReminderDispatches
-- ---------------------------------------------------------------------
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
        DeliveryChannel nvarchar(20) NOT NULL,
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
    ALTER TABLE AttendanceReminderDispatches ADD DeliveryChannel nvarchar(20) NOT NULL CONSTRAINT DF_AttendanceReminderDispatches_DeliveryChannel DEFAULT '';
IF COL_LENGTH('AttendanceReminderDispatches','SmsProviderReference') IS NULL
    ALTER TABLE AttendanceReminderDispatches ADD SmsProviderReference nvarchar(200) NULL;
IF COL_LENGTH('AttendanceReminderDispatches','SmsStatus') IS NULL
    ALTER TABLE AttendanceReminderDispatches ADD SmsStatus nvarchar(50) NULL;
IF COL_LENGTH('AttendanceReminderDispatches','EventType') IS NULL
    ALTER TABLE AttendanceReminderDispatches ADD EventType int NOT NULL CONSTRAINT DF_AttendanceReminderDispatches_EventType DEFAULT 0;

-- ---------------------------------------------------------------------
-- 7. AttendanceReminderPolicies
-- ---------------------------------------------------------------------
IF OBJECT_ID('AttendanceReminderPolicies','U') IS NULL
BEGIN
    CREATE TABLE AttendanceReminderPolicies (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        CenterId uniqueidentifier NULL,
        CheckInFirstReminderMinutes int NOT NULL,
        CheckInSecondReminderMinutes int NOT NULL,
        CheckOutFirstReminderMinutes int NOT NULL,
        CheckOutSecondReminderMinutes int NOT NULL,
        CorrectionRequestDeadlineWorkingDays int NOT NULL,
        CorrectionRequestsPerMonthWithoutEscalation int NOT NULL,
        IsActive bit NOT NULL,
        TimeZoneId nvarchar(max) NOT NULL CONSTRAINT DF_AttendanceReminderPolicies_TimeZoneId DEFAULT N'Asia/Tehran',
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_AttendanceReminderPolicies PRIMARY KEY (Id)
    );
END

IF COL_LENGTH('AttendanceReminderPolicies','TimeZoneId') IS NULL
    ALTER TABLE AttendanceReminderPolicies ADD TimeZoneId nvarchar(max) NOT NULL CONSTRAINT DF_AttendanceReminderPolicies_TimeZoneId DEFAULT N'Asia/Tehran';

-- ---------------------------------------------------------------------
-- 8. CenterSmsPolicies
-- ---------------------------------------------------------------------
IF OBJECT_ID('CenterSmsPolicies','U') IS NULL
BEGIN
    CREATE TABLE CenterSmsPolicies (
        Id uniqueidentifier NOT NULL,
        OrganizationId uniqueidentifier NOT NULL,
        CenterId uniqueidentifier NOT NULL,
        SmsEnabled bit NOT NULL,
        LateArrivalSmsEnabled bit NOT NULL,
        MissingCheckInSmsEnabled bit NOT NULL,
        MissingCheckOutSmsEnabled bit NOT NULL,
        AttendanceReminderSmsEnabled bit NOT NULL,
        CorrectionRequestSmsEnabled bit NOT NULL,
        GracePeriodMinutes int NOT NULL,
        CheckInFirstMinutes int NOT NULL,
        CheckInSecondMinutes int NOT NULL,
        CheckOutFirstMinutes int NOT NULL,
        CheckOutSecondMinutes int NOT NULL,
        MaxReminderAttempts int NOT NULL,
        NotificationStartHour time NULL,
        NotificationEndHour time NULL,
        RecipientPolicy nvarchar(50) NOT NULL,
        ManagerNotificationsEnabled bit NOT NULL,
        TimeZoneId nvarchar(100) NOT NULL,
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId uniqueidentifier NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId uniqueidentifier NULL,
        IsDeleted bit NOT NULL,
        DeletedAtUtc datetime2 NULL,
        DeletedByUserId uniqueidentifier NULL,
        CONSTRAINT PK_CenterSmsPolicies PRIMARY KEY (Id)
    );
END

IF COL_LENGTH('CenterSmsPolicies','TimeZoneId') IS NULL
    ALTER TABLE CenterSmsPolicies ADD TimeZoneId nvarchar(100) NOT NULL CONSTRAINT DF_CenterSmsPolicies_TimeZoneId DEFAULT N'Asia/Tehran';
IF COL_LENGTH('CenterSmsPolicies','NotificationStartHour') IS NULL
    ALTER TABLE CenterSmsPolicies ADD NotificationStartHour time NULL;
IF COL_LENGTH('CenterSmsPolicies','NotificationEndHour') IS NULL
    ALTER TABLE CenterSmsPolicies ADD NotificationEndHour time NULL;
IF COL_LENGTH('CenterSmsPolicies','RecipientPolicy') IS NULL
    ALTER TABLE CenterSmsPolicies ADD RecipientPolicy nvarchar(50) NOT NULL CONSTRAINT DF_CenterSmsPolicies_RecipientPolicy DEFAULT '';
IF COL_LENGTH('CenterSmsPolicies','ManagerNotificationsEnabled') IS NULL
    ALTER TABLE CenterSmsPolicies ADD ManagerNotificationsEnabled bit NOT NULL CONSTRAINT DF_CenterSmsPolicies_ManagerNotificationsEnabled DEFAULT 0;
IF COL_LENGTH('CenterSmsPolicies','MaxReminderAttempts') IS NULL
    ALTER TABLE CenterSmsPolicies ADD MaxReminderAttempts int NOT NULL CONSTRAINT DF_CenterSmsPolicies_MaxReminderAttempts DEFAULT 0;

-- ---------------------------------------------------------------------
-- 9. Indexes (all guarded)
-- ---------------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_EmployeeId' AND object_id = OBJECT_ID('AttendanceRecords'))
    CREATE UNIQUE INDEX IX_AttendanceRecords_EmployeeId ON AttendanceRecords(EmployeeId) WHERE [CheckOutTime] IS NULL AND [IsDeleted] = 0;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_EmployeeId_CheckInIdempotencyKey' AND object_id = OBJECT_ID('AttendanceRecords'))
    CREATE UNIQUE INDEX IX_AttendanceRecords_EmployeeId_CheckInIdempotencyKey ON AttendanceRecords(EmployeeId, CheckInIdempotencyKey) WHERE [CheckInIdempotencyKey] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_EmployeeId_CheckOutIdempotencyKey' AND object_id = OBJECT_ID('AttendanceRecords'))
    CREATE UNIQUE INDEX IX_AttendanceRecords_EmployeeId_CheckOutIdempotencyKey ON AttendanceRecords(EmployeeId, CheckOutIdempotencyKey) WHERE [CheckOutIdempotencyKey] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_EmployeeId_CheckOutTime' AND object_id = OBJECT_ID('AttendanceRecords'))
    CREATE INDEX IX_AttendanceRecords_EmployeeId_CheckOutTime ON AttendanceRecords(EmployeeId, CheckOutTime);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_OrganizationId_EmployeeId_CheckInTime' AND object_id = OBJECT_ID('AttendanceRecords'))
    CREATE INDEX IX_AttendanceRecords_OrganizationId_EmployeeId_CheckInTime ON AttendanceRecords(OrganizationId, EmployeeId, CheckInTime);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceRecords_TrustedDeviceId_CheckInTime' AND object_id = OBJECT_ID('AttendanceRecords'))
    CREATE INDEX IX_AttendanceRecords_TrustedDeviceId_CheckInTime ON AttendanceRecords(TrustedDeviceId, CheckInTime) WHERE [TrustedDeviceId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceCorrectionRequests_EmployeeId_Status' AND object_id = OBJECT_ID('AttendanceCorrectionRequests'))
    CREATE INDEX IX_AttendanceCorrectionRequests_EmployeeId_Status ON AttendanceCorrectionRequests(EmployeeId, Status);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceCorrectionRequests_OrganizationId_CenterId_Status' AND object_id = OBJECT_ID('AttendanceCorrectionRequests'))
    CREATE INDEX IX_AttendanceCorrectionRequests_OrganizationId_CenterId_Status ON AttendanceCorrectionRequests(OrganizationId, CenterId, Status);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceCorrectionAudits_OrganizationId_EmployeeId' AND object_id = OBJECT_ID('AttendanceCorrectionAudits'))
    CREATE INDEX IX_AttendanceCorrectionAudits_OrganizationId_EmployeeId ON AttendanceCorrectionAudits(OrganizationId, EmployeeId);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceIncompleteFlags_DedupeKey' AND object_id = OBJECT_ID('AttendanceIncompleteFlags'))
    CREATE UNIQUE INDEX IX_AttendanceIncompleteFlags_DedupeKey ON AttendanceIncompleteFlags(DedupeKey);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceIncompleteFlags_OrganizationId_EmployeeId_AttendanceDate' AND object_id = OBJECT_ID('AttendanceIncompleteFlags'))
    CREATE INDEX IX_AttendanceIncompleteFlags_OrganizationId_EmployeeId_AttendanceDate ON AttendanceIncompleteFlags(OrganizationId, EmployeeId, AttendanceDate);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceReminderDeliveries_EmployeeId_AttendanceDate_ReminderKind_Stage' AND object_id = OBJECT_ID('AttendanceReminderDeliveries'))
    CREATE UNIQUE INDEX IX_AttendanceReminderDeliveries_EmployeeId_AttendanceDate_ReminderKind_Stage ON AttendanceReminderDeliveries(EmployeeId, AttendanceDate, ReminderKind, Stage);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceReminderDispatches_DedupeKey' AND object_id = OBJECT_ID('AttendanceReminderDispatches'))
    CREATE UNIQUE INDEX IX_AttendanceReminderDispatches_DedupeKey ON AttendanceReminderDispatches(DedupeKey);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceReminderDispatches_OrganizationId_EmployeeId_AttendanceDate' AND object_id = OBJECT_ID('AttendanceReminderDispatches'))
    CREATE INDEX IX_AttendanceReminderDispatches_OrganizationId_EmployeeId_AttendanceDate ON AttendanceReminderDispatches(OrganizationId, EmployeeId, AttendanceDate);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceReminderDispatches_Status_DueAtUtc' AND object_id = OBJECT_ID('AttendanceReminderDispatches'))
    CREATE INDEX IX_AttendanceReminderDispatches_Status_DueAtUtc ON AttendanceReminderDispatches(Status, DueAtUtc);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AttendanceReminderPolicies_OrganizationId_CenterId' AND object_id = OBJECT_ID('AttendanceReminderPolicies'))
    CREATE UNIQUE INDEX IX_AttendanceReminderPolicies_OrganizationId_CenterId ON AttendanceReminderPolicies(OrganizationId, CenterId) WHERE [CenterId] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CenterSmsPolicies_OrganizationId_CenterId' AND object_id = OBJECT_ID('CenterSmsPolicies'))
    CREATE UNIQUE INDEX IX_CenterSmsPolicies_OrganizationId_CenterId ON CenterSmsPolicies(OrganizationId, CenterId);

-- ---------------------------------------------------------------------
-- 10. Legacy cross-table constraints (guarded, not validated retroactively)
-- ---------------------------------------------------------------------
IF OBJECT_ID('AttendanceCorrectionRequests','U') IS NOT NULL
   AND OBJECT_ID('AttendanceRecords','U') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('AttendanceCorrectionRequests') AND is_primary_key = 1)
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_AttendanceRecords_CheckInCorrectionRequest')
BEGIN
    ALTER TABLE AttendanceRecords WITH NOCHECK ADD CONSTRAINT FK_AttendanceRecords_CheckInCorrectionRequest
        FOREIGN KEY (CheckInCorrectionRequestId) REFERENCES AttendanceCorrectionRequests(Id);
END

IF OBJECT_ID('AttendanceCorrectionRequests','U') IS NOT NULL
   AND OBJECT_ID('AttendanceRecords','U') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('AttendanceCorrectionRequests') AND is_primary_key = 1)
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_AttendanceRecords_CheckOutCorrectionRequest')
BEGIN
    ALTER TABLE AttendanceRecords WITH NOCHECK ADD CONSTRAINT FK_AttendanceRecords_CheckOutCorrectionRequest
        FOREIGN KEY (CheckOutCorrectionRequestId) REFERENCES AttendanceCorrectionRequests(Id);
END

-- ---------------------------------------------------------------------
-- 11. Migration history: record the consolidated baseline and this
--     compatibility migration so future EF Core updates do not try to
--     recreate existing tables. Old history rows are kept unchanged.
-- ---------------------------------------------------------------------
IF OBJECT_ID('__EFMigrationsHistory_Attendance','U') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory_Attendance] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory_Attendance] PRIMARY KEY ([MigrationId])
    );
END

IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory_Attendance] WHERE [MigrationId] = N'20261222131502_init_Attendance')
    INSERT INTO [__EFMigrationsHistory_Attendance] ([MigrationId], [ProductVersion])
    VALUES (N'20261222131502_init_Attendance', N'10.0.15');

IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory_Attendance] WHERE [MigrationId] = N'20261223110859_AddAttendanceProductionCompatibility')
    INSERT INTO [__EFMigrationsHistory_Attendance] ([MigrationId], [ProductVersion])
    VALUES (N'20261223110859_AddAttendanceProductionCompatibility', N'10.0.15');

COMMIT;
GO
