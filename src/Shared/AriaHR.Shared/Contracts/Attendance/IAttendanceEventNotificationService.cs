namespace AriaHR.Shared.Contracts.Attendance;

public interface IAttendanceEventNotificationService
{
    Task NotifyLateArrivalAsync(AttendanceEventNotification request, CancellationToken cancellationToken = default);
    Task NotifyMissingCheckInAsync(AttendanceEventNotification request, CancellationToken cancellationToken = default);
    Task NotifyMissingCheckOutAsync(AttendanceEventNotification request, CancellationToken cancellationToken = default);
    Task NotifyCorrectionRequestSubmittedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default);
    Task NotifyCorrectionRequestApprovedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default);
    Task NotifyCorrectionRequestRejectedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default);
    Task NotifyCorrectionRequestReturnedAsync(AttendanceCorrectionNotification request, CancellationToken cancellationToken = default);
}

public sealed class AttendanceEventNotification
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid EmployeeUserId { get; set; }
    public Guid? ManagerUserId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public int? DelayMinutes { get; set; }
    public Guid? RelatedEntityId { get; set; }
}

public sealed class AttendanceCorrectionNotification
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid EmployeeUserId { get; set; }
    public Guid? ManagerUserId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public Guid? RequestId { get; set; }
    public string? Status { get; set; }
}