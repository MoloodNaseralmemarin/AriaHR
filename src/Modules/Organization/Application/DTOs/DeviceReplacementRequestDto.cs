using AriaHR.Shared;

namespace AriaHR.Modules.Organization.Application.DTOs;

/// <summary>
/// DTO for device replacement request read operations.
/// </summary>
public class DeviceReplacementRequestDto
{
    /// <summary>
    /// The unique identifier of the replacement request.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The employee who requested the replacement.
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// The ID of the old (currently registered) trusted device.
    /// </summary>
    public Guid OldTrustedDeviceId { get; set; }

    /// <summary>
    /// The new device identifier that will be activated upon approval.
    /// </summary>
    public string NewDeviceId { get; set; } = string.Empty;

    /// <summary>
    /// The reason the employee provided for replacing the device.
    /// </summary>
    public string ReplacementReason { get; set; } = string.Empty;

    /// <summary>
    /// The current status of the request.
    /// </summary>
    public DeviceReplacementRequestStatus Status { get; set; }

    /// <summary>
    /// The rejection reason, if the request was rejected by a manager.
    /// </summary>
    public string? RejectionReason { get; set; }

    /// <summary>
    /// The employee (manager) who approved the request.
    /// </summary>
    public Guid? ApprovedByUserId { get; set; }

    /// <summary>
    /// The timestamp when the request was approved.
    /// </summary>
    public DateTime? ApprovedAtUtc { get; set; }

    /// <summary>
    /// The employee (manager) who rejected the request.
    /// </summary>
    public Guid? RejectedByUserId { get; set; }

    /// <summary>
    /// The timestamp when the request was rejected.
    /// </summary>
    public DateTime? RejectedAtUtc { get; set; }

    /// <summary>
    /// The timestamp when the request was cancelled.
    /// </summary>
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>
    /// The timestamp when the request was created.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// The center the employee belongs to.
    /// </summary>
    public Guid OrganizationId { get; set; }

    public string? NewDeviceName { get; set; }
    public string? NewDevicePlatform { get; set; }

    /// <summary>
    /// Valid status values for the replacement request.
    /// </summary>
    public enum DeviceReplacementRequestStatus
    {
        Pending,
        Approved,
        Rejected,
        Cancelled
    }
}