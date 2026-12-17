using AriaHR.Shared;

namespace AriaHR.Modules.Organization.Application.DTOs;

/// <summary>
/// DTO for approving a device replacement request.
/// </summary>
public class ApproveDeviceReplacementRequestDto
{
    /// <summary>
    /// The ID of the replacement request to approve.
    /// </summary>
    public Guid RequestId { get; set; }

    /// <summary>
    /// The ID of the new device to activate.
    /// </summary>
    public string NewDeviceId { get; set; } = string.Empty;

    /// <summary>
    /// This property is kept for API compatibility but the rejection reason
    /// is not valid for approval operations.
    /// </summary>
    [Obsolete("Not used for approval operations")]
    public string RejectionReason { get; set; } = string.Empty;
}