namespace AriaHR.Modules.Organization.Application.DTOs;

public class CenterStatusUpdateRequestDto
{
    public bool IsActive { get; set; }

    /// <summary>
    /// Required when deactivating a center; ignored (and cleared) on activation.
    /// </summary>
    public string? Reason { get; set; }
}
