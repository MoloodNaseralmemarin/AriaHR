using AriaHR.Modules.Organization.Application.DTOs;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateOrganizationStatus;

public interface IUpdateOrganizationStatusUseCase
{
    Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        CenterStatusUpdateRequestDto request,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default);
}