using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Enums;
using AriaHR.Modules.Requests.Domain.Entities;

namespace AriaHR.Modules.Requests.Application.UseCases.ApproveIncentiveLeaveUsage;

public class ApproveIncentiveLeaveUsageUseCase : IApproveIncentiveLeaveUsageUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _entitlementRepository;
    private readonly IIncentiveLeaveUsageRepository _usageRepository;

    public ApproveIncentiveLeaveUsageUseCase(
        IIncentiveLeaveEntitlementRepository entitlementRepository,
        IIncentiveLeaveUsageRepository usageRepository)
    {
        _entitlementRepository = entitlementRepository ?? throw new ArgumentNullException(nameof(entitlementRepository));
        _usageRepository = usageRepository ?? throw new ArgumentNullException(nameof(usageRepository));
    }

    public async Task<IncentiveLeaveUsageDto> ExecuteAsync(
        Guid id,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) throw new ArgumentException("شناسه الزامی است.", nameof(id));
        if (userId == Guid.Empty) throw new ArgumentException("شناسه کاربر الزامی است.", nameof(userId));

        await _usageRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            var usage = await _usageRepository.GetByIdAsync(id, cancellationToken);
            if (usage == null) throw new KeyNotFoundException("استفاده مرخصی تشویقی یافت نشد.");

            if (!isSystemAdmin)
            {
                if (userOrganizationId == Guid.Empty || usage.OrganizationId != userOrganizationId)
                    throw new UnauthorizedAccessException("این درخواست متعلق به سازمان شما نمی‌باشد.");
            }

            if (usage.Status != RequestStatus.Pending)
                throw new InvalidOperationException("تنها درخواست‌های در انتظار قابل تایید می‌باشند.");

            var entitlement = await _entitlementRepository.GetByIdAsync(usage.EntitlementId, cancellationToken);
            if (entitlement == null || entitlement.IsDeleted) throw new KeyNotFoundException("تخصیص مرخصی تشویقی یافت نشد.");

            var (periodStart, periodEnd) = GetPeriodWindow(entitlement.Period, usage.Date, entitlement.EffectiveStartDate);
            decimal usedAmount = await _usageRepository.GetUsedAmountAsync(entitlement.Id, periodStart, periodEnd, cancellationToken);
            if (usedAmount + usage.Amount > entitlement.AllocatedAmount)
                throw new InvalidOperationException("سهمیه کافی برای تایید این درخواست وجود ندارد.");

            var now = DateTime.UtcNow;
            usage.Status = RequestStatus.Approved;
            usage.ApprovedAt = now;
            usage.ApprovedBy = userId;
            usage.UpdatedAtUtc = now;
            usage.UpdatedByUserId = userId;

            await _usageRepository.UpdateAsync(usage, cancellationToken);
            await _usageRepository.SaveChangesAsync(cancellationToken);
            await _usageRepository.CommitTransactionAsync(cancellationToken);

            return Map(usage);
        }
        catch
        {
            await _usageRepository.RollbackTransactionAsync(cancellationToken);
            throw;
        }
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

    private static IncentiveLeaveUsageDto Map(IncentiveLeaveUsage u) => new()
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
    };
}