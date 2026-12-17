using AriaHR.Shared;

namespace AriaHR.Modules.Organization.Application.DTOs;

/// <summary>
/// DTO for rejecting a device replacement request.
/// </summary>
public class RejectDeviceReplacementRequestDto
{
    /// <summary>
    /// The ID of the replacement request to reject.
    /// </summary>
    public Guid RequestId { get; set; }

    /// <summary>
    /// The rejection reason provided by the manager.
    /// </summary>
    public string RejectionReason { get; set; } = string.Empty;
}