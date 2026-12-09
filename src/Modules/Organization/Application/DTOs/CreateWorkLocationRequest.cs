using System.Text.Json.Serialization;

namespace AriaHR.Modules.Organization.Application.DTOs;

public class CreateWorkLocationRequest
{
    public Guid? OrganizationId { get; set; }
    public string? Name { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal AllowedRadiusInMeters { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Attendance verification mode of this work location: <c>GPS_ONLY</c> (default) or <c>QR_CODE_AND_GPS</c>.
    /// The mode drives whether a QR code is required; it can never be supplied by an attendance request.
    /// </summary>
    public string? AttendanceVerificationMode { get; set; }

    /// <summary>
    /// Alias for <see cref="AttendanceVerificationMode"/>. Older clients sent the value under this name, and an
    /// unknown member was silently dropped, which made every location default to GPS + QR. Both names now bind.
    /// </summary>
    [JsonPropertyName("attendanceVerificationMethod")]
    public string? AttendanceVerificationMethod
    {
        get => AttendanceVerificationMode;
        set => AttendanceVerificationMode = value;
    }

    /// <summary>
    /// QR settings are only meaningful in <c>QR_CODE_AND_GPS</c>. They are optional and are ignored in
    /// <c>GPS_ONLY</c>, where QR scanning is disabled.
    /// </summary>
    /// <summary>QR mode name: <c>Static</c> or <c>Dynamic</c>. Parsed server-side.</summary>
    public string? QrCodeMode { get; set; }

    /// <summary>
    /// Legacy flag. It is only consulted when no mode is supplied at all. A missing value must never imply
    /// GPS + QR, so the default is <c>null</c> (GPS only) instead of <c>true</c>.
    /// </summary>
    public bool? QrCodeEnabled { get; set; }

    public int? QrRotationIntervalMinutes { get; set; }
}
