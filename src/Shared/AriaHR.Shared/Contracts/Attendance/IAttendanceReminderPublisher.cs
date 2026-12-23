namespace AriaHR.Shared.Contracts.Attendance;

/// <summary>
/// A reminder notification to deliver to one employee.
/// </summary>
public sealed record AttendanceReminderMessage(
    Guid ReminderId,
    Guid OrganizationId,
    Guid EmployeeId,
    Guid RecipientUserId,
    string Title,
    string Message,
    string ReminderStage,
    DateOnly AttendanceDate,
    DateTime DueAtUtc);

/// <summary>
/// Delivers an attendance reminder through the existing Notification module.
/// Implemented in the Notification infrastructure so the Attendance module never
/// writes to another module's database.
/// </summary>
public interface IAttendanceReminderPublisher
{
    /// <summary>
    /// Publishes the in-app notification and triggers push delivery.
    /// Must be idempotent for the same reminder identifier.
    /// </summary>
    Task<Guid> PublishAsync(AttendanceReminderMessage message, CancellationToken cancellationToken = default);
}
