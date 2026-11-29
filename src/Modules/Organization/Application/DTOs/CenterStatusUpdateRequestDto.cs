namespace AriaHR.Modules.Organization.Application.DTOs;

public class CenterStatusUpdateRequestDto
{
    public bool IsActive { get; set; }
    public string? Reason { get; set; }
}
