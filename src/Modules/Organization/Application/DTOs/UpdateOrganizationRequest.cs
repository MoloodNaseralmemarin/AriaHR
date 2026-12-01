using AriaHR.Modules.Organization.Domain.Enums;

namespace AriaHR.Modules.Organization.Application.DTOs;

/// <summary>
/// Body of <c>PUT /api/organizations/{organizationId}</c>.
/// Center identity (name/code/mobile) is normalized and validated server-side.
/// </summary>
public class UpdateOrganizationRequest
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public OrganizationType Type { get; set; }
    public string? NationalIdentifier { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
}
