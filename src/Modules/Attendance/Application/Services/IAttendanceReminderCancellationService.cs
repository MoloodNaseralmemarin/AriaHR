namespace AriaHR.Modules.Attendance.Application.Services;

/// <summary>
/// Cancels pending attendance reminders for one employee and local attendance date.
/// Called after a valid attendance event is registered.
/// </summary>
public interface IAttendanceReminderCancellationService
{
    Task CancelPendingAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        CancellationToken cancellationToken = default);

    Task CancelPendingAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        string reminderKind,
        CancellationToken cancellationToken = default);

    Task CancelPendingCheckInRemindersAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        CancellationToken cancellationToken = default);

    Task CancelPendingCheckOutRemindersAsync(
        Guid organizationId,
        Guid employeeId,
        DateTime eventTimeUtc,
        CancellationToken cancellationToken = default);
}