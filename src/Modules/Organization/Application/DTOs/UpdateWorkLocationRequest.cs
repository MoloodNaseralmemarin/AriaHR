using System.Text.Json.Serialization;

namespace AriaHR.Modules.Organization.Application.DTOs;

public class UpdateWorkLocationRequest
{
    public string? Name { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal AllowedRadiusInMeters { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// New attendance verification mode: <c>GPS_ONLY</c> or <c>QR_CODE_AND_GPS</c>.
    /// When omitted the work location keeps its current mode. Switching to <c>GPS_ONLY</c> disables the
    /// QR code of this work location; switching to <c>QR_CODE_AND_GPS</c> enables and (if needed) issues one.
    /// </summary>
    public string? AttendanceVerificationMode { get; set; }

    /// <summary>
    /// Alias for <see cref="AttendanceVerificationMode"/>, kept so clients that use the older property name
    /// can never have their selection silently dropped.
    /// </summary>
    [JsonPropertyName("attendanceVerificationMethod")]
    public string? AttendanceVerificationMethod
    {
        get => AttendanceVerificationMode;
        set => AttendanceVerificationMode = value;
    }

    /// <summary>
    /// QR configuration, only applied when the resulting mode is <c>QR_CODE_AND_GPS</c>.
    /// Omitted values keep the stored configuration.
    /// </summary>
    /// <summary>QR mode name: <c>Static</c> or <c>Dynamic</c>. Parsed server-side.</summary>
    public string? QrCodeMode { get; set; }

    public int? QrRotationIntervalMinutes { get; set; }
}
