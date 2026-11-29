using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;

namespace AriaHR.Modules.Organization.Application.UseCases.GetOrganization;

public class GetOrganizationUseCase : IGetOrganizationUseCase
{
    private readonly IOrganizationRepository _organizationRepository;

    public GetOrganizationUseCase(IOrganizationRepository organizationRepository)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
    }

    public async Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.", nameof(organizationId));
        }

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        if (!isSystemAdmin && userOrganizationId != organization.Id)
        {
            throw new UnauthorizedAccessException("شما دسترسی به اطلاعات این مرکز را ندارید.");
        }

        return new OrganizationDto
        {
            Id = organization.Id,
            Name = organization.Name,
            Code = organization.Code,
            NationalIdentifier = organization.NationalIdentifier,
            Phone = organization.Phone,
            Address = organization.Address,
            ManagerFirstName = organization.ManagerFirstName,
            ManagerLastName = organization.ManagerLastName,
            ManagerMobile = organization.ManagerMobile,
            IsActive = organization.IsActive,
            DeactivationReason = organization.DeactivationReason,
            OrganizationType = organization.OrganizationType,
            CreatedAtUtc = organization.CreatedAtUtc,
            CreatedByUserId = organization.CreatedByUserId,
            UpdatedAtUtc = organization.UpdatedAtUtc,
            UpdatedByUserId = organization.UpdatedByUserId
        };
    }
}