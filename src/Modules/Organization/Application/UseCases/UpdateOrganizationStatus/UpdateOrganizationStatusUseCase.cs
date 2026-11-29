using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateOrganizationStatus;

public class UpdateOrganizationStatusUseCase : IUpdateOrganizationStatusUseCase
{
    private readonly IOrganizationRepository _organizationRepository;

    public UpdateOrganizationStatusUseCase(IOrganizationRepository organizationRepository)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
    }

    public async Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        CenterStatusUpdateRequestDto request,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.", nameof(organizationId));
        }

        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        if (!isSystemAdmin && userOrganizationId != organization.Id)
        {
            throw new UnauthorizedAccessException("شما دسترسی به تغییر وضعیت این مرکز را ندارید.");
        }

        if (!request.IsActive && string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new ArgumentException("دلیل غیرفعال‌سازی الزامی است.", nameof(request.Reason));
        }

        var now = DateTime.UtcNow;
        var reason = request.IsActive ? null : request.Reason!.Trim();

        organization.IsActive = request.IsActive;
        organization.DeactivationReason = reason;
        organization.UpdatedAtUtc = now;
        organization.UpdatedByUserId = currentUserId;

        var history = new OrganizationStatusHistory
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            IsActive = request.IsActive,
            Reason = reason,
            ChangedAtUtc = now,
            ChangedByUserId = currentUserId,
            CreatedAtUtc = now,
            CreatedByUserId = currentUserId
        };

        await _organizationRepository.UpdateAsync(organization, cancellationToken);
        await _organizationRepository.AddStatusHistoryAsync(history, cancellationToken);
        await _organizationRepository.SaveChangesAsync(cancellationToken);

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