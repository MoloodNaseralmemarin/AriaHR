namespace AriaHR.Modules.Organization.Application.DTOs;

public class UpdateWorkLocationRequest
{
    public string? Name { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public decimal AllowedRadiusInMeters { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// New attendance verification method: <c>GPS_ONLY</c> or <c>QR_CODE_AND_GPS</c>.
    /// When omitted the work location keeps its current mode. Switching to <c>GPS_ONLY</c> disables the
    /// QR code of this work location; switching to <c>QR_CODE_AND_GPS</c> enables and (if needed) issues one.
    /// </summary>
    public string? AttendanceVerificationMode { get; set; }
}
