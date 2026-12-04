using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Attendance authentication configuration of the signed-in employee's own center.
/// The frontend uses it to show only the required authentication steps; every rule is re-enforced on the server,
/// so hiding or altering UI controls has no security effect.
/// </summary>
public class AttendanceAuthenticationConfigDto
{
    public Guid OrganizationId { get; set; }

    public AttendanceMethod AttendanceMethod { get; set; }

    /// <summary>Always true: both supported methods require a validated GPS fix.</summary>
    public bool GpsRequired { get; set; } = true;

    /// <summary>True when the center is configured with <c>GPS_AND_QR</c> (camera and QR scan required).</summary>
    public bool QrCodeRequired { get; set; }

    /// <summary>
    /// Primary work location of the center, used for informative distance feedback before submitting.
    /// It is display metadata only; the authoritative geofence decision is always made server-side.
    /// </summary>
    public Guid? WorkLocationId { get; set; }

    public string? WorkLocationName { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public decimal? AllowedRadiusInMeters { get; set; }

    /// <summary>Accuracy limit (metres) beyond which a GPS reading is rejected server-side.</summary>
    public double MaxGpsAccuracyInMeters { get; set; }
}
