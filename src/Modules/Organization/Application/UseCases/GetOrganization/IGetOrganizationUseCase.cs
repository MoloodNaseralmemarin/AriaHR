using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases.GetOrganization;

public interface IGetOrganizationUseCase
{
    Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);
}