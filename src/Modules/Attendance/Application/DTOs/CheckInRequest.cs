namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Body of <c>POST /api/attendance/check-in</c>.
/// Every value is untrusted input. The selected work location decides whether <see cref="QRCodeToken"/> is
/// required, and the coordinates, accuracy and distance are always validated on the server against that location.
/// </summary>
public class CheckInRequest
{
    /// <summary>
    /// Informational only. The verification mode is read from the selected work location, never from this value.
    /// </summary>
    public string Method { get; set; } = "GPS";

    /// <summary>
    /// Selected work location. Required. It must exist, be active and belong to the employee's own center.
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
    /// Required for <c>QR_CODE_AND_GPS</c> work locations and rejected for <c>GPS_ONLY</c> work locations.
    /// The token must belong to the selected work location.
    /// </summary>
    public string? QRCodeToken { get; set; }

    public string? DeviceInfo { get; set; }
    public string? IPAddress { get; set; }
    public string? Notes { get; set; }

    public Guid? DeviceId { get; set; }
    public Guid? ChallengeId { get; set; }
    public string? Signature { get; set; }

    /// <summary>
    /// Client-generated, securely persisted device identifier. It is sent with every attendance request;
    /// the server stores only its hash and validates it together with the challenge signature.
    /// </summary>
    public string? DeviceIdentifier { get; set; }
}
