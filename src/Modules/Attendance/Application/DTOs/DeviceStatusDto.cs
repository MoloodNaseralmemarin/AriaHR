namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Employee-visible status of the current attendance device.
/// </summary>
public class DeviceStatusDto
{
    public Guid? DeviceId { get; set; }
    public string? DeviceName { get; set; }
    public string? DeviceType { get; set; }
    public bool IsCurrentDeviceTrusted { get; set; }
    public string ApprovalStatus { get; set; } = "Unknown";
    public bool IsAttendanceAllowed { get; set; }
    public DateTime? RegistrationDate { get; set; }
    public DateTime? ApprovalDate { get; set; }
    public string? PendingRequestStatus { get; set; }
    public string? RejectionReason { get; set; }
    public string? StatusMessage { get; set; }
}