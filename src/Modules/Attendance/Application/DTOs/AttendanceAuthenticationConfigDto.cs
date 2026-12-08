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

    /// <summary>
    /// Verification mode of the primary work location (or of the center when it has no active location).
    /// Display metadata only; each work location's own mode governs the server-side enforcement.
    /// </summary>
    public AttendanceMethod AttendanceMethod { get; set; }

    /// <summary><c>GPS_ONLY</c> or <c>QR_CODE_AND_GPS</c> name of the primary work location mode.</summary>
    public string AttendanceVerificationMode { get; set; } = string.Empty;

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

    /// <summary>Every active work location with its own verification mode.</summary>
    public IReadOnlyList<WorkLocationVerificationConfigDto> WorkLocations { get; set; } = new List<WorkLocationVerificationConfigDto>();
}
