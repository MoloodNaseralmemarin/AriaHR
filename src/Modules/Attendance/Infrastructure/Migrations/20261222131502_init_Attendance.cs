using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Attendance.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class init_Attendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceCorrectionAudits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrectionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttendanceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Decision = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OriginalAttendanceJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OriginalCheckInTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OriginalCheckOutTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OriginalMethod = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OriginalDeviceInfo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RequestedCheckInTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RequestedCheckOutTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EffectiveCheckInTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EffectiveCheckOutTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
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
                    table.PrimaryKey("PK_AttendanceCorrectionAudits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceCorrectionRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrectionType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RequestedCheckInTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RequestedCheckOutTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ReviewerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReviewerNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RequiresEscalation = table.Column<bool>(type: "bit", nullable: false),
                    IsManualCorrection = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_AttendanceCorrectionRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceIncompleteFlags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttendanceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DetectedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DedupeKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_AttendanceIncompleteFlags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CheckInTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CheckOutTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CheckInLatitude = table.Column<double>(type: "float", nullable: true),
                    CheckInLongitude = table.Column<double>(type: "float", nullable: true),
                    CheckOutLatitude = table.Column<double>(type: "float", nullable: true),
                    CheckOutLongitude = table.Column<double>(type: "float", nullable: true),
                    CheckInAccuracy = table.Column<double>(type: "float", nullable: true),
                    CheckOutAccuracy = table.Column<double>(type: "float", nullable: true),
                    CheckInDistanceInMeters = table.Column<double>(type: "float", nullable: true),
                    CheckOutDistanceInMeters = table.Column<double>(type: "float", nullable: true),
                    CheckInLocationTimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CheckOutLocationTimestampUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CheckInIdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CheckOutIdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    WorkLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QRCodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TrustedDeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Method = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IsWithinGeofence = table.Column<bool>(type: "bit", nullable: false),
                    DeviceInfo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IPAddress = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeviceValidated = table.Column<bool>(type: "bit", nullable: true),
                    EffectiveCheckInTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EffectiveCheckOutTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsIncomplete = table.Column<bool>(type: "bit", nullable: false),
                    IncompleteReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ManualCorrectionApplied = table.Column<bool>(type: "bit", nullable: false),
                    CheckInCorrectionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CheckOutCorrectionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecordSource = table.Column<string>(type: "nvarchar(max)", nullable: true),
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
                    table.PrimaryKey("PK_AttendanceRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceReminderDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReminderKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    ScheduledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeliveredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Cancelled = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_AttendanceReminderDeliveries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceReminderDispatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    DueAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DedupeKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NotificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeliveryChannel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SmsProviderReference = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SmsStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EventType = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_AttendanceReminderDispatches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceReminderPolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CheckInFirstReminderMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckInSecondReminderMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckOutFirstReminderMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckOutSecondReminderMinutes = table.Column<int>(type: "int", nullable: false),
                    CorrectionRequestDeadlineWorkingDays = table.Column<int>(type: "int", nullable: false),
                    CorrectionRequestsPerMonthWithoutEscalation = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(max)", nullable: false),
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
                    table.PrimaryKey("PK_AttendanceReminderPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CenterSmsPolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CenterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LateArrivalSmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    MissingCheckInSmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    MissingCheckOutSmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AttendanceReminderSmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CorrectionRequestSmsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    GracePeriodMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckInFirstMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckInSecondMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckOutFirstMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckOutSecondMinutes = table.Column<int>(type: "int", nullable: false),
                    MaxReminderAttempts = table.Column<int>(type: "int", nullable: false),
                    NotificationStartHour = table.Column<TimeOnly>(type: "time", nullable: true),
                    NotificationEndHour = table.Column<TimeOnly>(type: "time", nullable: true),
                    RecipientPolicy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ManagerNotificationsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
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
                    table.PrimaryKey("PK_CenterSmsPolicies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrectionAudits_OrganizationId_EmployeeId",
                table: "AttendanceCorrectionAudits",
                columns: new[] { "OrganizationId", "EmployeeId" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrectionRequests_EmployeeId_Status",
                table: "AttendanceCorrectionRequests",
                columns: new[] { "EmployeeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrectionRequests_OrganizationId_CenterId_Status",
                table: "AttendanceCorrectionRequests",
                columns: new[] { "OrganizationId", "CenterId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceIncompleteFlags_DedupeKey",
                table: "AttendanceIncompleteFlags",
                column: "DedupeKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceIncompleteFlags_OrganizationId_EmployeeId_AttendanceDate",
                table: "AttendanceIncompleteFlags",
                columns: new[] { "OrganizationId", "EmployeeId", "AttendanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_EmployeeId",
                table: "AttendanceRecords",
                column: "EmployeeId",
                unique: true,
                filter: "[CheckOutTime] IS NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_EmployeeId_CheckInIdempotencyKey",
                table: "AttendanceRecords",
                columns: new[] { "EmployeeId", "CheckInIdempotencyKey" },
                unique: true,
                filter: "[CheckInIdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_EmployeeId_CheckOutIdempotencyKey",
                table: "AttendanceRecords",
                columns: new[] { "EmployeeId", "CheckOutIdempotencyKey" },
                unique: true,
                filter: "[CheckOutIdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_EmployeeId_CheckOutTime",
                table: "AttendanceRecords",
                columns: new[] { "EmployeeId", "CheckOutTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_OrganizationId_EmployeeId_CheckInTime",
                table: "AttendanceRecords",
                columns: new[] { "OrganizationId", "EmployeeId", "CheckInTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_TrustedDeviceId_CheckInTime",
                table: "AttendanceRecords",
                columns: new[] { "TrustedDeviceId", "CheckInTime" },
                filter: "[TrustedDeviceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceReminderDeliveries_EmployeeId_AttendanceDate_ReminderKind_Stage",
                table: "AttendanceReminderDeliveries",
                columns: new[] { "EmployeeId", "AttendanceDate", "ReminderKind", "Stage" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceReminderDispatches_DedupeKey",
                table: "AttendanceReminderDispatches",
                column: "DedupeKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceReminderDispatches_OrganizationId_EmployeeId_AttendanceDate",
                table: "AttendanceReminderDispatches",
                columns: new[] { "OrganizationId", "EmployeeId", "AttendanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceReminderDispatches_Status_DueAtUtc",
                table: "AttendanceReminderDispatches",
                columns: new[] { "Status", "DueAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceReminderPolicies_OrganizationId_CenterId",
                table: "AttendanceReminderPolicies",
                columns: new[] { "OrganizationId", "CenterId" },
                unique: true,
                filter: "[CenterId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CenterSmsPolicies_OrganizationId_CenterId",
                table: "CenterSmsPolicies",
                columns: new[] { "OrganizationId", "CenterId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceCorrectionAudits");

            migrationBuilder.DropTable(
                name: "AttendanceCorrectionRequests");

            migrationBuilder.DropTable(
                name: "AttendanceIncompleteFlags");

            migrationBuilder.DropTable(
                name: "AttendanceRecords");

            migrationBuilder.DropTable(
                name: "AttendanceReminderDeliveries");

            migrationBuilder.DropTable(
                name: "AttendanceReminderDispatches");

            migrationBuilder.DropTable(
                name: "AttendanceReminderPolicies");

            migrationBuilder.DropTable(
                name: "CenterSmsPolicies");
        }
    }
}
