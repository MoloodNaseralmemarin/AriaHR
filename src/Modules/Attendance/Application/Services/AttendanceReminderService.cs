using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Shared.Services;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Utils;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Attendance.Application.Services;

/// <summary>
/// Plans reminder rows for scheduled shifts and dispatches due reminders through the
/// Notification module. Planning and dispatch are idempotent and safe to repeat after a restart.
/// </summary>
public sealed class AttendanceReminderService : IAttendanceReminderCancellationService
{
        private readonly IAttendanceScheduleLookupService _scheduleLookup;
    private readonly IAttendanceReminderRepository _reminderRepository;
    private readonly IAttendanceRecordRepository _attendanceRepository;
    private readonly IAttendanceReminderPublisher? _publisher;
    private readonly IAttendanceEmployeeDirectory _employeeDirectory;
    private readonly ICenterSmsPolicyRepository? _centerSmsPolicyRepository;
    private readonly ILeaveLookupService? _leaveLookupService;
    private readonly AttendanceReminderOptions _options;
    private readonly ILogger<AttendanceReminderService>? _logger;

    public AttendanceReminderService(
        IAttendanceScheduleLookupService scheduleLookup,
        IAttendanceReminderRepository reminderRepository,
        IAttendanceRecordRepository attendanceRepository,
        IAttendanceReminderPublisher? publisher,
        IAttendanceEmployeeDirectory employeeDirectory,
        ILeaveLookupService? leaveLookupService = null,
        AttendanceReminderOptions? options = null,
        ILogger<AttendanceReminderService>? logger = null,
        ICenterSmsPolicyRepository? centerSmsPolicyRepository = null)
    {
        _scheduleLookup = scheduleLookup ?? throw new ArgumentNullException(nameof(scheduleLookup));
        _reminderRepository = reminderRepository ?? throw new ArgumentNullException(nameof(reminderRepository));
        _attendanceRepository = attendanceRepository ?? throw new ArgumentNullException(nameof(attendanceRepository));
        _publisher = publisher;
        _employeeDirectory = employeeDirectory ?? throw new ArgumentNullException(nameof(employeeDirectory));
        _leaveLookupService = leaveLookupService;
        _options = options ?? new AttendanceReminderOptions();
        _logger = logger;
        _centerSmsPolicyRepository = centerSmsPolicyRepository;
    }

    public async Task<int> PlanAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var utcNow = NormalizeUtc(nowUtc);
        var created = 0;

        // Use the default organization timezone for choosing candidate local dates.
        // Each assignment is still scheduled using its own organization's policy timezone.
        var defaultZone = TimezoneHelper.ResolveTimeZone(null);
        var today = TimezoneHelper.ConvertUtcToLocalDate(utcNow, defaultZone);

        for (int offset = -Math.Max(0, _options.ScheduleLookbackDays); offset <= 1; offset++)
        {
            var localDate = today.AddDays(offset);
            var assignments = await _scheduleLookup.GetAssignmentsForDateAsync(null, localDate, cancellationToken);

            foreach (var assignment in assignments)
            {
                if (!assignment.IsShiftActive)
                {
                    continue;
                }

                if (IsCancelledAssignment(assignment.AssignmentStatus))
                {
                    continue;
                }

                if (await _scheduleLookup.IsHolidayAsync(assignment.OrganizationId, assignment.Date, cancellationToken))
                {
                    continue;
                }

                var policy = await _reminderRepository.GetPolicyAsync(assignment.OrganizationId, false, cancellationToken);
                var reminderPolicy = policy ?? new AttendanceReminderPolicy();
                if (policy != null && !policy.IsActive)
                {
                    continue;
                }

                if (_leaveLookupService != null &&
                    await _leaveLookupService.IsEmployeeOnApprovedLeaveAsync(assignment.EmployeeId, utcNow, cancellationToken))
                {
                    continue;
                }

                var timeZone = TimezoneHelper.ResolveTimeZone(reminderPolicy.TimeZoneId);
                var attendanceState = await EvaluateAttendanceStateAsync(
                    assignment.EmployeeId,
                    assignment.Date,
                    timeZone,
                    cancellationToken);

                if (attendanceState.HasValidCheckIn && attendanceState.HasValidCheckOut)
                {
                    continue;
                }

                var shiftStartDate = assignment.Date;
                var shiftEndDate = assignment.EndTime <= assignment.StartTime
                    ? assignment.Date.AddDays(1)
                    : assignment.Date;

                var stages = new List<(ReminderStage Stage, DateOnly Date, TimeOnly Time, bool CheckOut)>
                {
                    (ReminderStage.CheckInFirst, shiftStartDate, assignment.StartTime.AddMinutes(reminderPolicy.CheckInFirstReminderMinutes), false),
                    (ReminderStage.CheckInSecond, shiftStartDate, assignment.StartTime.AddMinutes(reminderPolicy.CheckInSecondReminderMinutes), false),
                    (ReminderStage.CheckOutFirst, shiftEndDate, assignment.EndTime.AddMinutes(reminderPolicy.CheckOutFirstReminderMinutes), true),
                    (ReminderStage.CheckOutSecond, shiftEndDate, assignment.EndTime.AddMinutes(reminderPolicy.CheckOutSecondReminderMinutes), true)
                };

                foreach (var stage in stages)
                {
                    if (!stage.CheckOut && attendanceState.HasValidCheckIn)
                    {
                        continue;
                    }

                    if (stage.CheckOut && attendanceState.HasValidCheckOut)
                    {
                        continue;
                    }

                    var dueAtUtc = TimezoneHelper.ConvertLocalToUtc(stage.Date, stage.Time, timeZone);
                    var dedupeKey = BuildDedupeKey(
                        assignment.EmployeeId,
                        assignment.ShiftAssignmentId,
                        assignment.Date,
                        stage.Stage);

                    if (await _reminderRepository.DispatchExistsAsync(dedupeKey, cancellationToken))
                    {
                        continue;
                    }

                    var dispatch = new AttendanceReminderDispatch
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = assignment.OrganizationId,
                        EmployeeId = assignment.EmployeeId,
                        ShiftId = assignment.ShiftId,
                        ShiftAssignmentId = assignment.ShiftAssignmentId,
                        AttendanceDate = assignment.Date,
                        Stage = stage.Stage,
                        DueAtUtc = dueAtUtc,
                        Status = ReminderStatus.Pending,
                        DedupeKey = dedupeKey,
                        CreatedAtUtc = utcNow
                    };

                    await _reminderRepository.AddDispatchAsync(dispatch, cancellationToken);
                    created++;
                }
            }
        }

        if (created > 0)
        {
            await _reminderRepository.SaveChangesAsync(cancellationToken);
        }

        return created;
    }

    public async Task<int> DispatchDueAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var utcNow = NormalizeUtc(nowUtc);
        var due = await _reminderRepository.GetPendingDueAsync(utcNow, _options.BatchSize, cancellationToken);
        var processed = 0;

        foreach (var dispatch in due)
        {
            if (!_reminderRepository.TryClaimForDispatch(dispatch))
            {
                continue;
            }

            var policy = await _reminderRepository.GetPolicyAsync(dispatch.OrganizationId, false, cancellationToken);
            var timeZone = TimezoneHelper.ResolveTimeZone((policy ?? new AttendanceReminderPolicy()).TimeZoneId);

            var centerPolicy = _centerSmsPolicyRepository == null
                ? null
                : await _centerSmsPolicyRepository.GetByCenterAsync(dispatch.OrganizationId, dispatch.OrganizationId, cancellationToken);

            if (centerPolicy != null && (!centerPolicy.SmsEnabled || !centerPolicy.AttendanceReminderSmsEnabled))
            {
                dispatch.Status = ReminderStatus.Cancelled;
                dispatch.LastError = "Notification event disabled by center policy.";
                await _reminderRepository.SaveChangesAsync(cancellationToken);
                continue;
            }

            if (centerPolicy != null && centerPolicy.NotificationStartHour.HasValue && centerPolicy.NotificationEndHour.HasValue)
            {
                var centerTimeZone = TimezoneHelper.ResolveTimeZone(centerPolicy.TimeZoneId);
                var localNow = TimezoneHelper.ConvertUtcToLocalDateTime(utcNow, centerTimeZone);
                var localTime = TimeOnly.FromDateTime(localNow);
                var start = centerPolicy.NotificationStartHour.Value;
                var end = centerPolicy.NotificationEndHour.Value;
                var within = start <= end
                    ? localTime >= start && localTime <= end
                    : localTime >= start || localTime <= end;

                if (!within)
                {
                    dispatch.Status = ReminderStatus.Cancelled;
                    dispatch.LastError = "Outside configured notification hours.";
                    await _reminderRepository.SaveChangesAsync(cancellationToken);
                    continue;
                }
            }

            var state = await EvaluateAttendanceStateAsync(
                dispatch.EmployeeId,
                dispatch.AttendanceDate,
                timeZone,
                cancellationToken);

            bool isCheckOutStage = dispatch.Stage is ReminderStage.CheckOutFirst or ReminderStage.CheckOutSecond;

            if ((!isCheckOutStage && state.HasValidCheckIn) || (isCheckOutStage && state.HasValidCheckOut))
            {
                dispatch.Status = ReminderStatus.Cancelled;
                dispatch.LastError = "Attendance event already registered.";
                await _reminderRepository.SaveChangesAsync(cancellationToken);
                continue;
            }

            try
            {
                if (_publisher == null)
                {
                    dispatch.LastError = "Notification infrastructure is unavailable.";
                    await FailOrRetryAsync(dispatch, cancellationToken);
                    continue;
                }

                var recipientUserId = await _employeeDirectory.GetUserIdForEmployeeAsync(dispatch.EmployeeId, cancellationToken);
                if (!recipientUserId.HasValue || recipientUserId.Value == Guid.Empty)
                {
                    dispatch.LastError = "Employee user account not found.";
                    await FailOrRetryAsync(dispatch, cancellationToken);
                    continue;
                }

                var title = isCheckOutStage ? "یادآوری ثبت خروج" : "یادآوری ثبت ورود";
                var message = isCheckOutStage
                    ? "خروج شما برای شیفت امروز ثبت نشده است. لطفاً خروج خود را ثبت کنید."
                    : "ورود شما برای شیفت امروز ثبت نشده است. لطفاً ورود خود را ثبت کنید.";

                var notificationId = await _publisher.PublishAsync(
                    new AttendanceReminderMessage(
                        dispatch.Id,
                        dispatch.OrganizationId,
                        dispatch.EmployeeId,
                        recipientUserId.Value,
                        title,
                        message,
                        dispatch.Stage.ToString(),
                        dispatch.AttendanceDate,
                        dispatch.DueAtUtc),
                    cancellationToken);

                dispatch.NotificationId = notificationId;
                dispatch.Status = ReminderStatus.Sent;
                dispatch.SentAtUtc = utcNow;
                dispatch.LastError = null;
                await _reminderRepository.SaveChangesAsync(cancellationToken);
                processed++;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Attendance reminder {ReminderId} delivery failed.", dispatch.Id);
                dispatch.LastError = ex.Message;
                await FailOrRetryAsync(dispatch, cancellationToken);
            }
        }

        return processed;
    }

    public Task CancelPendingAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        CancellationToken cancellationToken = default)
        => CancelPendingByKindAsync(organizationId, employeeId, eventTimeUtc, null, cancellationToken);

    public Task CancelPendingAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        string reminderKind,
        CancellationToken cancellationToken = default)
    {
        bool? checkOut = null;
        if (!string.IsNullOrWhiteSpace(reminderKind))
        {
            if (reminderKind.Contains("CheckOut", StringComparison.OrdinalIgnoreCase))
            {
                checkOut = true;
            }
            else if (reminderKind.Contains("CheckIn", StringComparison.OrdinalIgnoreCase))
            {
                checkOut = false;
            }
        }

        return CancelPendingByKindAsync(organizationId, employeeId, eventTimeUtc, checkOut, cancellationToken);
    }

    public Task CancelPendingCheckInRemindersAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        CancellationToken cancellationToken = default)
        => CancelPendingByKindAsync(organizationId, employeeId, eventTimeUtc, false, cancellationToken);

    public Task CancelPendingCheckOutRemindersAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        CancellationToken cancellationToken = default)
        => CancelPendingByKindAsync(organizationId, employeeId, eventTimeUtc, true, cancellationToken);

    private async Task CancelPendingByKindAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        bool? checkOutStageFilter,
        CancellationToken cancellationToken)
    {
        if (employeeId == Guid.Empty)
        {
            return;
        }

        var policy = await _reminderRepository.GetPolicyAsync(organizationId, false, cancellationToken);
        var timeZone = TimezoneHelper.ResolveTimeZone((policy ?? new AttendanceReminderPolicy()).TimeZoneId);
        var localDate = TimezoneHelper.ConvertUtcToLocalDate(NormalizeUtc(eventTimeUtc), timeZone);

        var dispatches = await _reminderRepository.GetDispatchesForEmployeeDateAsync(employeeId, localDate, cancellationToken);
        bool changed = false;

        foreach (var dispatch in dispatches)
        {
            if (dispatch.Status != ReminderStatus.Pending || dispatch.OrganizationId != organizationId)
            {
                continue;
            }

            bool isCheckOutStage = dispatch.Stage is ReminderStage.CheckOutFirst or ReminderStage.CheckOutSecond;
            if (checkOutStageFilter.HasValue && checkOutStageFilter.Value != isCheckOutStage)
            {
                continue;
            }

            dispatch.Status = ReminderStatus.Cancelled;
            dispatch.LastError = "Attendance event registered.";
            dispatch.UpdatedAtUtc = DateTime.UtcNow;
            changed = true;
        }

        if (changed)
        {
            await _reminderRepository.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task FailOrRetryAsync(AttendanceReminderDispatch dispatch, CancellationToken cancellationToken)
    {
        // Attempts is incremented when the dispatch is claimed for processing.
        // Do not increment again here to avoid double counting.
        if (dispatch.Attempts > _options.MaxAttempts)
        {
            dispatch.Status = ReminderStatus.Failed;
        }
        else
        {
            dispatch.Status = ReminderStatus.Pending;
        }

        await _reminderRepository.SaveChangesAsync(cancellationToken);
    }

    private async Task<(bool HasValidCheckIn, bool HasValidCheckOut)> EvaluateAttendanceStateAsync(
        Guid employeeId,
        DateOnly localDate,
        TimeZoneInfo timeZone,
        CancellationToken cancellationToken)
    {
        var startUtc = TimezoneHelper.ConvertLocalToUtc(localDate, TimeOnly.MinValue, timeZone);
        var endUtc = TimezoneHelper.ConvertLocalToUtc(localDate.AddDays(1), TimeOnly.MinValue, timeZone);
        var records = await _attendanceRepository.GetByEmployeeBetweenUtcAsync(employeeId, startUtc, endUtc, cancellationToken);

        bool hasValidCheckIn = false;
        bool hasValidCheckOut = false;

        foreach (var record in records)
        {
            var checkIn = record.EffectiveCheckInTimeUtc ?? record.CheckInTime;
            var checkOut = record.EffectiveCheckOutTimeUtc ?? record.CheckOutTime;

            if (checkIn != default)
            {
                hasValidCheckIn = true;
            }

            if (checkOut.HasValue)
            {
                hasValidCheckOut = true;
            }
        }

        // A check-out without a valid check-in is not a valid check-out for suppression purposes.
        if (!hasValidCheckIn)
        {
            hasValidCheckOut = false;
        }

        return (hasValidCheckIn, hasValidCheckOut);
    }

    private static bool IsCancelledAssignment(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return false;
        }

        return status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || status.Equals("Canceled", StringComparison.OrdinalIgnoreCase)
            || status.Equals("Inactive", StringComparison.OrdinalIgnoreCase)
            || status.Equals("Rejected", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildDedupeKey(Guid employeeId, Guid assignmentId, DateOnly date, ReminderStage stage)
        => $"{employeeId:N}|{assignmentId:N}|{date:yyyyMMdd}|{stage}";

    private static DateTime NormalizeUtc(DateTime value)
        => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
}
