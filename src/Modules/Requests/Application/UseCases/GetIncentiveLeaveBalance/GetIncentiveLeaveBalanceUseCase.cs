using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveBalance;

public class GetIncentiveLeaveBalanceUseCase : IGetIncentiveLeaveBalanceUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _entitlementRepository;
    private readonly IIncentiveLeaveUsageRepository _usageRepository;

    public GetIncentiveLeaveBalanceUseCase(
        IIncentiveLeaveEntitlementRepository entitlementRepository,
        IIncentiveLeaveUsageRepository usageRepository)
    {
        _entitlementRepository = entitlementRepository ?? throw new ArgumentNullException(nameof(entitlementRepository));
        _usageRepository = usageRepository ?? throw new ArgumentNullException(nameof(usageRepository));
    }

    public async Task<IncentiveLeaveBalanceDto> ExecuteAsync(
        Guid entitlementId,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        if (entitlementId == Guid.Empty) throw new ArgumentException("شناسه الزامی است.", nameof(entitlementId));

        var entitlement = await _entitlementRepository.GetByIdAsync(entitlementId, cancellationToken);
        if (entitlement == null) throw new KeyNotFoundException("تخصیص مرخصی تشویقی یافت نشد.");

        if (!isSystemAdmin)
        {
            if (userOrganizationId == Guid.Empty || entitlement.OrganizationId != userOrganizationId)
                throw new UnauthorizedAccessException("این تخصیص متعلق به سازمان شما نمی‌باشد.");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var (periodStart, periodEnd) = GetPeriodWindow(entitlement.Period, today, entitlement.EffectiveStartDate);
        decimal usedAmount = await _usageRepository.GetUsedAmountAsync(entitlement.Id, periodStart, periodEnd, cancellationToken);
        decimal remaining = entitlement.AllocatedAmount - usedAmount;
        if (remaining < 0) remaining = 0;

        return new IncentiveLeaveBalanceDto
        {
            EntitlementId = entitlement.Id,
            EmployeeId = entitlement.EmployeeId,
            Period = entitlement.Period,
            Unit = entitlement.Unit,
            AllocatedAmount = entitlement.AllocatedAmount,
            UsedAmount = usedAmount,
            RemainingAmount = remaining,
            EffectiveStartDate = entitlement.EffectiveStartDate,
            ExpirationDate = entitlement.ExpirationDate,
            IsActive = entitlement.IsActive
        };
    }

    private static (DateOnly start, DateOnly end) GetPeriodWindow(IncentiveLeavePeriod period, DateOnly date, DateOnly effectiveStart)
    {
        switch (period)
        {
            case IncentiveLeavePeriod.Weekly:
                int diff = ((int)date.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
                var wStart = date.AddDays(-diff);
                return (wStart, wStart.AddDays(6));
            case IncentiveLeavePeriod.Monthly:
                var mStart = new DateOnly(date.Year, date.Month, 1);
                var mEnd = mStart.AddMonths(1).AddDays(-1);
                return (mStart, mEnd);
            case IncentiveLeavePeriod.Yearly:
                return (new DateOnly(date.Year, 1, 1), new DateOnly(date.Year, 12, 31));
            default:
                return (date, date);
        }
    }
}