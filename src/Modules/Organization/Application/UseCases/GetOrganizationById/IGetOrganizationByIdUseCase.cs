using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases.GetOrganizationById;

public interface IGetOrganizationByIdUseCase
{
    Task<OrganizationDto> ExecuteAsync(Guid organizationId, CancellationToken cancellationToken = default);
}
