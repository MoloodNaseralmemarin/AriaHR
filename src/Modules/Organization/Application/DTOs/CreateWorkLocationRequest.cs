using AriaHR.Modules.Organization.Domain.Enums;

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
    /// Attendance verification method of this work location: <c>GPS_ONLY</c> (default) or <c>QR_CODE_AND_GPS</c>.
    /// The mode drives whether a QR code is required; it can never be supplied by an attendance request.
    /// </summary>
    public string? AttendanceVerificationMode { get; set; }

    public QrCodeMode QrCodeMode { get; set; } = QrCodeMode.Static;
    public bool QrCodeEnabled { get; set; } = true;
    public int? QrRotationIntervalMinutes { get; set; }
}
