namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// One active work location the signed-in employee may select for attendance registration.
/// The employee page uses this list to let the employee pick the site, then sends
/// <c>workLocationId</c> with every attendance request. These values never authorize attendance by
/// themselves: the server reloads the location, checks the employee's center and enforces its rules.
/// </summary>
public class AvailableWorkLocationDto
{
    public Guid WorkLocationId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Location description, when the domain model has one. <c>WorkLocation</c> currently stores coordinates
    /// only, so this stays null until an address field is added.
    /// </summary>
    public string? Address { get; set; }

    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }

    /// <summary>Geofence radius the server uses for this location.</summary>
    public decimal AllowedRadiusInMeters { get; set; }

    /// <summary>
    /// Absolute GPS accuracy limit (metres) the server applies when admitting a reading.
    /// It comes from server configuration and is independent of <see cref="AllowedRadiusInMeters"/>;
    /// the employee page uses it only to show an immediate, accurate low-accuracy message.
    /// </summary>
    public double MaxGpsAccuracyInMeters { get; set; }

    /// <summary><c>GPS_ONLY</c> or <c>QR_CODE_AND_GPS</c>. Only these two values are accepted.</summary>
    public string AttendanceVerificationMode { get; set; } = string.Empty;

    /// <summary>Always true: both supported modes require a validated GPS fix.</summary>
    public bool GpsRequired { get; set; } = true;

    /// <summary>True when the selected location also requires a QR scan (<c>QR_CODE_AND_GPS</c>).</summary>
    public bool QrCodeRequired { get; set; }

    /// <summary>True when this location can currently produce a scannable QR code.</summary>
    public bool QrCodeEnabled { get; set; }

    public int QrRotationIntervalMinutes { get; set; }
}
