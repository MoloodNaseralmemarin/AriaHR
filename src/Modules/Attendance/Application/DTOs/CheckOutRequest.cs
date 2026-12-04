namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Body of <c>POST /api/attendance/check-out</c>.
/// Check-out applies exactly the same authentication rules as check-in: GPS is always validated and a QR code
/// is required when the employee's center is configured with <c>GPS_AND_QR</c>.
/// </summary>
public class CheckOutRequest
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? Accuracy { get; set; }

    /// <summary>
    /// Optional capture time of the GPS reading. When present it must be fresh; when omitted the server
    /// stamps the validated reading with its own UTC time.
    /// </summary>
    public DateTime? LocationTimestampUtc { get; set; }

    /// <summary>
    /// Required for <c>GPS_AND_QR</c> centers, rejected for <c>GPS_ONLY</c> centers.
    /// </summary>
    public string? QRCodeToken { get; set; }

    public string? DeviceInfo { get; set; }
    public string? IPAddress { get; set; }
    public string? Notes { get; set; }
}
