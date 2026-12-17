using AriaHR.Shared;

namespace AriaHR.Modules.Organization.Domain.Entities;

/// <summary>
/// DeviceReplacementRequest entity managing manager-approved device replacement workflow.
/// An employee can request to replace their currently registered device.
/// The request must be approved by the center manager before the new device becomes active.
/// </summary>
public class DeviceReplacementRequest : BaseEntity
{
    /// <summary>
    /// The employee requesting the device replacement.
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// The currently registered (old) trusted device that will be revoked upon approval.
    /// </summary>
    public Guid OldTrustedDeviceId { get; set; }

    /// <summary>
    /// The new device identifier that will be activated upon manager approval.
    /// </summary>
    public string NewDeviceId { get; set; } = string.Empty;

    /// <summary>
    /// The reason the employee provided for replacing the device.
    /// </summary>
    public string ReplacementReason { get; set; } = string.Empty;

    /// <summary>
    /// The status of the replacement request.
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
    /// The center the employee belongs to (for manager authorization).
    /// </summary>
    public Guid OrganizationId { get; set; }

    /// <navigation>
    /// The employee who requested the replacement.
    /// </navigation>
    public Employee Employee { get; set; } = null!;

    /// <summary>
    /// Valid status values for the replacement request.
    /// </summary>
    public enum DeviceReplacementRequestStatus
    {
        /// <summary>
        /// Request has been submitted and is pending manager review.
        /// </summary>
        Pending,

        /// <summary>
        /// Manager has approved the request; the new device is now active.
        /// </summary>
        Approved,

        /// <summary>
        /// Manager has rejected the request; the existing device remains active.
        /// </summary>
        Rejected,

        /// <summary>
        /// The request has been cancelled by the employee.
        /// </summary>
        Cancelled
    }
}