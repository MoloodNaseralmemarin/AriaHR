using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlements;

public class GetIncentiveLeaveEntitlementsUseCase : IGetIncentiveLeaveEntitlementsUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _repository;

    public GetIncentiveLeaveEntitlementsUseCase(IIncentiveLeaveEntitlementRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<IReadOnlyList<IncentiveLeaveEntitlementDto>> ExecuteAsync(
        Guid? employeeId,
        Guid? organizationId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        Guid orgId;
        if (!isSystemAdmin)
        {
            if (userOrganizationId == Guid.Empty) throw new UnauthorizedAccessException("شناسه سازمان کاربر یافت نشد.");
            if (organizationId.HasValue && organizationId.Value != Guid.Empty && organizationId.Value != userOrganizationId)
                throw new UnauthorizedAccessException("امکان دسترسی به سازمان دیگر وجود ندارد.");
            orgId = userOrganizationId;
        }
        else
        {
            orgId = organizationId.HasValue && organizationId.Value != Guid.Empty ? organizationId.Value : userOrganizationId;
        }

        IReadOnlyList<AriaHR.Modules.Requests.Domain.Entities.IncentiveLeaveEntitlement> items;
        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
        {
            items = await _repository.GetByEmployeeIdAsync(employeeId.Value, cancellationToken);
            items = items.Where(e => e.OrganizationId == orgId).ToList();
        }
        else
        {
            items = await _repository.GetByOrganizationAsync(orgId, cancellationToken);
        }

        return items.Select(e => new IncentiveLeaveEntitlementDto
        {
            Id = e.Id,
            OrganizationId = e.OrganizationId,
            EmployeeId = e.EmployeeId,
            Period = e.Period,
            Unit = e.Unit,
            AllocatedAmount = e.AllocatedAmount,
            EffectiveStartDate = e.EffectiveStartDate,
            ExpirationDate = e.ExpirationDate,
            Description = e.Description,
            IsActive = e.IsActive,
            AutoApproveLateArrival = e.AutoApproveLateArrival,
            AutoApproveEarlyDeparture = e.AutoApproveEarlyDeparture,
            CreatedAtUtc = e.CreatedAtUtc
        }).ToList();
    }
}