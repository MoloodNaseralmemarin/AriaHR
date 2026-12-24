namespace AriaHR.Modules.Organization.Application.DTOs;

/// <summary>
/// Safe, non-sensitive device information exposed for an employee.
/// </summary>
public class EmployeeDeviceDto
{
    public string? DeviceName { get; set; }
    public string DeviceType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime RegisteredAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}