namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Body of <c>POST /api/attendance/check-in</c>.
/// Every value is untrusted input: the center's attendance method decides whether <see cref="QRCodeToken"/>
/// is required, and the coordinates, accuracy and distance are always validated on the server.
/// </summary>
public class CheckInRequest
{
    /// <summary>
    /// Informational only. The attendance method is read from the employee's center, never from this value.
    /// </summary>
    public string Method { get; set; } = "GPS";

    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? Accuracy { get; set; }

    /// <summary>
    /// Optional capture time of the GPS reading. When present it must be fresh; when omitted the server
    /// stamps the validated reading with its own UTC time.
    /// </summary>
    public DateTime? LocationTimestampUtc { get; set; }

    public Guid? WorkLocationId { get; set; }
    public string? QRCodeToken { get; set; }
    public string? DeviceInfo { get; set; }
    public string? IPAddress { get; set; }
    public string? Notes { get; set; }
}
