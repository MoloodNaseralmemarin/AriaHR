namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Body of <c>POST /api/attendance/check-out</c>.
/// Check-out applies the same authentication rules as check-in. The verification location is the work location
/// bound to the open attendance record; when that record has no location, <see cref="WorkLocationId"/> is required.
/// A request may not switch to a different work location than the bound one.
/// </summary>
public class CheckOutRequest
{
    /// <summary>
    /// Selected work location. Optional when the open attendance record already stores its work location,
    /// required otherwise. When supplied it must match the location of the open record.
    /// </summary>
    public Guid? WorkLocationId { get; set; }

    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? Accuracy { get; set; }

    /// <summary>
    /// Optional capture time of the GPS reading. When present it must be fresh; when omitted the server
    /// stamps the validated reading with its own UTC time.
    /// </summary>
    public DateTime? LocationTimestampUtc { get; set; }

    /// <summary>
    /// Required for <c>QR_CODE_AND_GPS</c> work locations, rejected for <c>GPS_ONLY</c> work locations.
    /// The token must belong to the verification location.
    /// </summary>
    public string? QRCodeToken { get; set; }

    public string? DeviceInfo { get; set; }
    public string? IPAddress { get; set; }
    public string? Notes { get; set; }

    public Guid? DeviceId { get; set; }
    public Guid? ChallengeId { get; set; }
    public string? Signature { get; set; }

    /// <summary>
    /// Client-generated, securely persisted device identifier. Check-out must come from the device that
    /// registered the employee's attendance session.
    /// </summary>
    public string? DeviceIdentifier { get; set; }
}
