using AriaHR.Shared;

namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// DTO for attendance records.
/// Now includes device binding information.
/// </summary>
public class AttendanceRecordDto
{
    /// <summary>
    /// The unique identifier of the attendance record.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The organization/center ID.
    /// </summary>
    public Guid OrganizationId { get; set; }

    /// <summary>
    /// The employee ID.
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// The employee's full name.
    /// </summary>
    public string? EmployeeFullName { get; set; }

    /// <summary>
    /// The check-in time.
    /// </summary>
    public DateTime CheckInTime { get; set; }

    /// <summary>
    /// The check-out time (null if not checked out).
    /// </summary>
    public DateTime? CheckOutTime { get; set; }

    /// <summary>
    /// The check-in latitude.
    /// </summary>
    public double? CheckInLatitude { get; set; }

    /// <summary>
    /// The check-in longitude.
    /// </summary>
    public double? CheckInLongitude { get; set; }

    /// <summary>
    /// The check-out latitude.
    /// </summary>
    public double? CheckOutLatitude { get; set; }

    /// <summary>
    /// The check-out longitude.
    /// </summary>
    public double? CheckOutLongitude { get; set; }

    /// <summary>
    /// The check-in accuracy in meters.
    /// </summary>
    public double? CheckInAccuracy { get; set; }

    /// <summary>
    /// The check-out accuracy in meters.
    /// </summary>
    public double? CheckOutAccuracy { get; set; }

    /// <summary>
    /// The check-in distance in meters from work location.
    /// </summary>
    public double? CheckInDistanceInMeters { get; set; }

    /// <summary>
    /// The check-out distance in meters from work location.
    /// </summary>
    public double? CheckOutDistanceInMeters { get; set; }

    /// <summary>
    /// The check-in location timestamp in UTC.
    /// </summary>
    public DateTime? CheckInLocationTimestampUtc { get; set; }

    /// <summary>
    /// The check-out location timestamp in UTC.
    /// </summary>
    public DateTime? CheckOutLocationTimestampUtc { get; set; }

    /// <summary>
    /// The check-in idempotency key.
    /// </summary>
    public string? CheckInIdempotencyKey { get; set; }

    /// <summary>
    /// The check-out idempotency key.
    /// </summary>
    public string? CheckOutIdempotencyKey { get; set; }

    /// <summary>
    /// The work location ID.
    /// </summary>
    public Guid? WorkLocationId { get; set; }

    /// <summary>
    /// The QR code ID.
    /// </summary>
    public Guid? QRCodeId { get; set; }

    /// <summary>
    /// The attendance method (GPS_ONLY or GPS_AND_QR).
    /// </summary>
    public string Method { get; set; } = string.Empty;

    /// <summary>
    /// The status of the attendance record.
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Indicates whether the employee is within the geofence.
    /// </summary>
    public bool IsWithinGeofence { get; set; }

    /// <summary>
    /// Device information string.
    /// </summary>
    public string? DeviceInfo { get; set; }

    /// <summary>
    /// IP address of the client.
    /// </summary>
    public string? IPAddress { get; set; }

    /// <summary>
    /// Notes for the attendance record.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// The ID of the trusted device used for this attendance operation, if any.
    /// </summary>
    public Guid? TrustedDeviceId { get; set; }

    /// <summary>
    /// Indicates whether the device was validated against the employee's active trusted device.
    /// </summary>
    public bool? DeviceValidated { get; set; }

    /// <summary>
    /// The approval ID, if applicable.
    /// </summary>
    public Guid? ApprovedBy { get; set; }

    /// <summary>
    /// The approval timestamp, if applicable.
    /// </summary>
    public DateTime? ApprovedAt { get; set; }

    /// <summary>
    /// The effective check-in time after an approved manual correction, if any.
    /// </summary>
    public DateTime? EffectiveCheckInTimeUtc { get; set; }

    /// <summary>
    /// The effective check-out time after an approved manual correction, if any.
    /// </summary>
    public DateTime? EffectiveCheckOutTimeUtc { get; set; }

    /// <summary>
    /// Actual attendance duration of this record in seconds, preserving sub-minute precision.
    /// Null when the record is incomplete (no check-out).
    /// </summary>
    public double? DurationSeconds { get; set; }

    /// <summary>
    /// The creation timestamp.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }
}