namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// QR + GPS attendance scan request. The employee identity is always taken from JWT claims, never from this body.
/// </summary>
public class ScanAttendanceRequest
{
    /// <summary>
    /// Selected work location. Required. The server loads it, checks that it is active and belongs to the
    /// employee's own center, and then applies that location's own verification mode and geofence.
    /// The frontend value never authorizes anything by itself.
    /// </summary>
    public Guid? WorkLocationId { get; set; }

    /// <summary>
    /// QR token. Required when the selected work location uses <c>QR_CODE_AND_GPS</c> and rejected when it uses
    /// <c>GPS_ONLY</c>. The token must belong to the selected work location.
    /// </summary>
    public string? QRCodeToken { get; set; }

    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public double? GpsAccuracyInMeters { get; set; }
    public DateTime? LocationTimestampUtc { get; set; }

    /// <summary>
    /// Optional explicit action: "CheckIn" or "CheckOut". When omitted the server determines it from the
    /// employee's active attendance record.
    /// </summary>
    public string? AttendanceAction { get; set; }

    public string? IdempotencyKey { get; set; }
    public string? DeviceInfo { get; set; }

    public string? Notes { get; set; }

    public Guid? DeviceId { get; set; }
    public Guid? ChallengeId { get; set; }
    public string? Signature { get; set; }

    /// <summary>
    /// Client-generated, securely persisted device identifier. Required with the challenge and signature.
    /// </summary>
    public string? DeviceIdentifier { get; set; }
}
