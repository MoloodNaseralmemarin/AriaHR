using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Entities;
using AriaHR.Modules.Requests.Domain.Enums;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveEntitlement;

public class CreateIncentiveLeaveEntitlementUseCase : ICreateIncentiveLeaveEntitlementUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _repository;
    private readonly IEmployeeLookupService _employeeLookupService;

    public CreateIncentiveLeaveEntitlementUseCase(
        IIncentiveLeaveEntitlementRepository repository,
        IEmployeeLookupService employeeLookupService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
    }

    public async Task<IncentiveLeaveEntitlementDto> ExecuteAsync(
        CreateIncentiveLeaveEntitlementRequest request,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (userId == Guid.Empty) throw new ArgumentException("شناسه کاربر الزامی است.", nameof(userId));
        if (request.EmployeeId == Guid.Empty) throw new ArgumentException("شناسه کارمند الزامی است.", nameof(request.EmployeeId));
        if (!Enum.IsDefined(typeof(IncentiveLeavePeriod), request.Period))
            throw new ArgumentException("دوره تخصیص معتبر نیست.", nameof(request.Period));
        if (!Enum.IsDefined(typeof(IncentiveLeaveUnit), request.Unit))
            throw new ArgumentException("واحد تخصیص معتبر نیست.", nameof(request.Unit));
        if (request.AllocatedAmount <= 0) throw new ArgumentException("مقدار تخصیص یافته باید بزرگتر از صفر باشد.", nameof(request.AllocatedAmount));
        if (request.EffectiveStartDate == default) throw new ArgumentException("تاریخ شروع اثر الزامی است.", nameof(request.EffectiveStartDate));
        if (request.ExpirationDate.HasValue && request.ExpirationDate.Value < request.EffectiveStartDate)
            throw new ArgumentException("تاریخ انقضا نمی‌تواند قبل از تاریخ شروع باشد.", nameof(request.ExpirationDate));

        Guid orgId;
        if (!isSystemAdmin)
        {
            if (userOrganizationId == Guid.Empty) throw new UnauthorizedAccessException("شناسه سازمان کاربر یافت نشد.");
            if (request.OrganizationId.HasValue && request.OrganizationId.Value != Guid.Empty && request.OrganizationId.Value != userOrganizationId)
                throw new UnauthorizedAccessException("امکان دسترسی به سازمان دیگر وجود ندارد.");
            orgId = userOrganizationId;
        }
        else
        {
            orgId = request.OrganizationId.HasValue && request.OrganizationId.Value != Guid.Empty
                ? request.OrganizationId.Value
                : userOrganizationId;
            if (orgId == Guid.Empty) throw new ArgumentException("شناسه سازمان الزامی است.", nameof(request.OrganizationId));
        }

        var employeeOrganizationId = await _employeeLookupService.GetEmployeeOrganizationAsync(
            request.EmployeeId,
            cancellationToken);

        if (!employeeOrganizationId.HasValue)
            throw new KeyNotFoundException("کارمند فعال و معتبری با شناسه واردشده یافت نشد.");

        if (employeeOrganizationId.Value != orgId)
            throw new UnauthorizedAccessException("امکان تخصیص مرخصی تشویقی به کارمند مرکز دیگر وجود ندارد.");

        var now = DateTime.UtcNow;
        var entity = new IncentiveLeaveEntitlement
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = request.EmployeeId,
            Period = request.Period,
            Unit = request.Unit,
            AllocatedAmount = request.AllocatedAmount,
            EffectiveStartDate = request.EffectiveStartDate,
            ExpirationDate = request.ExpirationDate,
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            IsActive = true,
            AutoApproveLateArrival = request.AutoApproveLateArrival,
            AutoApproveEarlyDeparture = request.AutoApproveEarlyDeparture,
            CreatedAtUtc = now,
            CreatedByUserId = userId
        };

        await _repository.AddAsync(entity, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return Map(entity);
    }

    private static IncentiveLeaveEntitlementDto Map(IncentiveLeaveEntitlement e) => new()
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
    };
}