using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Domain.Entities;

/// <summary>
/// AttendanceRecord entity recording attendance transactions.
/// Now includes device binding information for trust validation.
/// </summary>
public class AttendanceRecord : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public DateTime CheckInTime { get; set; }
    public DateTime? CheckOutTime { get; set; }
    public double? CheckInLatitude { get; set; }
    public double? CheckInLongitude { get; set; }
    public double? CheckOutLatitude { get; set; }
    public double? CheckOutLongitude { get; set; }
    public double? CheckInAccuracy { get; set; }
    public double? CheckOutAccuracy { get; set; }
    public double? CheckInDistanceInMeters { get; set; }
    public double? CheckOutDistanceInMeters { get; set; }
    public DateTime? CheckInLocationTimestampUtc { get; set; }
    public DateTime? CheckOutLocationTimestampUtc { get; set; }
    public string? CheckInIdempotencyKey { get; set; }
    public string? CheckOutIdempotencyKey { get; set; }
    public Guid? WorkLocationId { get; set; }
    public Guid? QRCodeId { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool IsWithinGeofence { get; set; }
    public string? DeviceInfo { get; set; }
    public string? IPAddress { get; set; }
    public string? Notes { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }

    /// <summary>
    /// The trusted device that was used for this attendance operation, if any.
    /// </summary>
    public Guid? TrustedDeviceId { get; set; }

    /// <summary>
    /// Indicates whether the device was validated against the employee's active trusted device.
    /// </summary>
    public bool? DeviceValidated { get; set; }
}