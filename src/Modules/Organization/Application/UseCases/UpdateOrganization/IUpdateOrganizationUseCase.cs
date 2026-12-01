using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateOrganization;

public interface IUpdateOrganizationUseCase
{
    Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        UpdateOrganizationRequest request,
        Guid currentUserId,
        CancellationToken cancellationToken = default);
}
