using AriaHR.Shared;

namespace AriaHR.Modules.Organization.Application.DTOs;

/// <summary>
/// DTO for submitting a device replacement request.
/// </summary>
public class SubmitDeviceReplacementRequestDto
{
    /// <summary>
    /// The employee ID submitting the request.
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// The organization/center ID the employee belongs to.
    /// </summary>
    public Guid OrganizationId { get; set; }

    /// <summary>
    /// The new device identifier to be activated upon approval.
    /// </summary>
    public string NewDeviceId { get; set; } = string.Empty;

    /// <summary>
    /// The reason the employee provided for replacing the device.
    /// </summary>
    public string ReplacementReason { get; set; } = string.Empty;
}