using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveUsages;

public class GetIncentiveLeaveUsagesUseCase : IGetIncentiveLeaveUsagesUseCase
{
    private readonly IIncentiveLeaveUsageRepository _repository;

    public GetIncentiveLeaveUsagesUseCase(IIncentiveLeaveUsageRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<IReadOnlyList<IncentiveLeaveUsageDto>> ExecuteAsync(
        Guid? employeeId,
        Guid? entitlementId,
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

        IReadOnlyList<AriaHR.Modules.Requests.Domain.Entities.IncentiveLeaveUsage> items;
        if (entitlementId.HasValue && entitlementId.Value != Guid.Empty)
            items = await _repository.GetByEntitlementIdAsync(entitlementId.Value, cancellationToken);
        else if (employeeId.HasValue && employeeId.Value != Guid.Empty)
            items = await _repository.GetByEmployeeIdAsync(employeeId.Value, cancellationToken);
        else
            items = await _repository.GetByOrganizationAsync(orgId, cancellationToken);

        items = items.Where(u => u.OrganizationId == orgId).ToList();

        return items.Select(u => new IncentiveLeaveUsageDto
        {
            Id = u.Id,
            OrganizationId = u.OrganizationId,
            EmployeeId = u.EmployeeId,
            EntitlementId = u.EntitlementId,
            UsageType = u.UsageType,
            Amount = u.Amount,
            Date = u.Date,
            StartTime = u.StartTime,
            EndTime = u.EndTime,
            Status = u.Status,
            Reason = u.Reason,
            RejectedReason = u.RejectedReason,
            ApprovedAt = u.ApprovedAt,
            ApprovedBy = u.ApprovedBy,
            CreatedAtUtc = u.CreatedAtUtc
        }).ToList();
    }
}