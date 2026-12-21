using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AriaHR.Modules.Attendance.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCenterSmsPolicyAndReminderExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CheckInCorrectionRequestId",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CheckOutCorrectionRequestId",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EffectiveCheckInTimeUtc",
                table: "AttendanceRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EffectiveCheckOutTimeUtc",
                table: "AttendanceRecords",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IncompleteReason",
                table: "AttendanceRecords",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsIncomplete",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ManualCorrectionApplied",
                table: "AttendanceRecords",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RecordSource",
                table: "AttendanceRecords",
                type: "nvarchar(max)",
                nullable: true);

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
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttendanceRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrectionType = table.Column<int>(type: "int", nullable: false),
                    RequestedCheckInTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RequestedCheckOutTimeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ReviewerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReviewNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RequiresAdditionalReview = table.Column<bool>(type: "bit", nullable: false),
                    IsClosedPeriod = table.Column<bool>(type: "bit", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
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
                    RemindersEnabled = table.Column<bool>(type: "bit", nullable: false),
                    CheckInFirstMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckInSecondMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckOutFirstMinutes = table.Column<int>(type: "int", nullable: false),
                    CheckOutSecondMinutes = table.Column<int>(type: "int", nullable: false),
                    CorrectionDeadlineWorkingDays = table.Column<int>(type: "int", nullable: false),
                    MonthlyCorrectionAllowance = table.Column<int>(type: "int", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ClosedPeriodCutoffDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                name: "IX_AttendanceCorrectionRequests_OrganizationId_EmployeeId_AttendanceDate",
                table: "AttendanceCorrectionRequests",
                columns: new[] { "OrganizationId", "EmployeeId", "AttendanceDate" });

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
                name: "IX_AttendanceReminderPolicies_OrganizationId",
                table: "AttendanceReminderPolicies",
                column: "OrganizationId",
                unique: true);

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
                name: "AttendanceReminderDispatches");

            migrationBuilder.DropTable(
                name: "AttendanceReminderPolicies");

            migrationBuilder.DropTable(
                name: "CenterSmsPolicies");

            migrationBuilder.DropColumn(
                name: "CheckInCorrectionRequestId",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "CheckOutCorrectionRequestId",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "EffectiveCheckInTimeUtc",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "EffectiveCheckOutTimeUtc",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "IncompleteReason",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "IsIncomplete",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "ManualCorrectionApplied",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "RecordSource",
                table: "AttendanceRecords");
        }
    }
}
