namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Display metadata for one active work location of the employee's center. Each location carries its own
/// verification mode; the employee page must show the QR step only when the matching location requires it.
/// These values never authorize attendance - the server re-resolves and enforces them.
/// </summary>
public class WorkLocationVerificationConfigDto
{
    public Guid WorkLocationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal AllowedRadiusInMeters { get; set; }

    /// <summary><c>GPS_ONLY</c> or <c>QR_CODE_AND_GPS</c>.</summary>
    public string AttendanceVerificationMode { get; set; } = string.Empty;

    public bool GpsRequired { get; set; } = true;
    public bool QrCodeRequired { get; set; }
}
