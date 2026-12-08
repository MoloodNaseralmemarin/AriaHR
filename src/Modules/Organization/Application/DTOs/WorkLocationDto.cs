using AriaHR.Modules.Organization.Domain.Enums;

namespace AriaHR.Modules.Organization.Application.DTOs;

public class WorkLocationDto
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal AllowedRadiusInMeters { get; set; }
    public bool IsActive { get; set; }

    /// <summary>Configured attendance verification method: <c>GPS_ONLY</c> or <c>QR_CODE_AND_GPS</c>.</summary>
    public string AttendanceVerificationMode { get; set; } = string.Empty;

    /// <summary>True when the work location requires a QR code in addition to GPS.</summary>
    public bool QrCodeRequired { get; set; }

    public string QrCodeMode { get; set; } = string.Empty;
    public bool QrCodeEnabled { get; set; }
    public int QrRotationIntervalMinutes { get; set; }
    public DateTime? QrCodeLastGeneratedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public Guid? UpdatedByUserId { get; set; }
}
