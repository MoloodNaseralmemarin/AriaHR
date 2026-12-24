using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Entities;
using AriaHR.Modules.Requests.Domain.Enums;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveUsage;

public class CreateIncentiveLeaveUsageUseCase : ICreateIncentiveLeaveUsageUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _entitlementRepository;
    private readonly IIncentiveLeaveUsageRepository _usageRepository;
    private readonly IEmployeeLookupService _employeeLookupService;

    public CreateIncentiveLeaveUsageUseCase(
        IIncentiveLeaveEntitlementRepository entitlementRepository,
        IIncentiveLeaveUsageRepository usageRepository,
        IEmployeeLookupService employeeLookupService)
    {
        _entitlementRepository = entitlementRepository ?? throw new ArgumentNullException(nameof(entitlementRepository));
        _usageRepository = usageRepository ?? throw new ArgumentNullException(nameof(usageRepository));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
    }

    public async Task<IncentiveLeaveUsageDto> ExecuteAsync(
        CreateIncentiveLeaveUsageRequest request,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (userId == Guid.Empty) throw new ArgumentException("شناسه کاربر الزامی است.", nameof(userId));
        if (request.EntitlementId == Guid.Empty) throw new ArgumentException("شناسه تخصیص الزامی است.", nameof(request.EntitlementId));
        if (request.Amount <= 0) throw new ArgumentException("مقدار استفاده باید بزرگتر از صفر باشد.", nameof(request.Amount));
        if (!Enum.IsDefined(typeof(IncentiveLeaveUsageType), request.UsageType))
            throw new ArgumentException("نوع استفاده از مرخصی تشویقی معتبر نیست.", nameof(request.UsageType));
        if (request.Date == default) throw new ArgumentException("تاریخ استفاده الزامی است.", nameof(request.Date));
        if (request.IdempotencyKey is { } idempotencyKey && idempotencyKey.Trim().Length > 100)
            throw new ArgumentException("شناسه یکتای درخواست نمی‌تواند بیش از ۱۰۰ کاراکتر باشد.", nameof(request.IdempotencyKey));
        if (request.Reason is { Length: > 500 })
            throw new ArgumentException("توضیحات نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.", nameof(request.Reason));
        if (request.StartTime.HasValue != request.EndTime.HasValue)
            throw new ArgumentException("زمان شروع و پایان باید هم‌زمان وارد شوند.");
        if (request.StartTime.HasValue && request.EndTime!.Value <= request.StartTime.Value)
            throw new ArgumentException("زمان پایان باید بعد از زمان شروع باشد.");

        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue) throw new InvalidOperationException("اطلاعات پرسنلی کاربر یافت نشد.");
        var (employeeId, organizationId) = employeeDetails.Value;

        await _usageRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            var entitlement = await _entitlementRepository.GetByIdAsync(request.EntitlementId, cancellationToken);
            if (entitlement == null || entitlement.IsDeleted) throw new KeyNotFoundException("تخصیص مرخصی تشویقی یافت نشد.");

            if (entitlement.OrganizationId != organizationId || entitlement.EmployeeId != employeeId)
                throw new UnauthorizedAccessException("این تخصیص متعلق به شما نمی‌باشد.");

            if (entitlement.Unit == IncentiveLeaveUnit.Hours && request.UsageType == IncentiveLeaveUsageType.FullDayAbsence)
                throw new ArgumentException("برای سهمیه ساعتی فقط تأخیر مجاز و خروج زودتر قابل ثبت است.");
            if (entitlement.Unit == IncentiveLeaveUnit.Days && request.UsageType != IncentiveLeaveUsageType.FullDayAbsence)
                throw new ArgumentException("برای سهمیه روزانه فقط غیبت یک روز کامل قابل ثبت است.");

            if (!entitlement.IsActive) throw new InvalidOperationException("تخصیص مرخصی تشویقی غیرفعال است.");
            if (request.Date < entitlement.EffectiveStartDate) throw new ArgumentException("تاریخ استفاده قبل از شروع اثر تخصیص است.");
            if (entitlement.ExpirationDate.HasValue && request.Date > entitlement.ExpirationDate.Value) throw new InvalidOperationException("تخصیص مرخصی تشویقی منقضی شده است.");

            // Idempotency
            if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
            {
                var existing = await _usageRepository.HasIdempotencyKeyAsync(entitlement.Id, request.IdempotencyKey.Trim(), cancellationToken);
                if (existing)
                {
                    var list = await _usageRepository.GetByEntitlementIdAsync(entitlement.Id, cancellationToken);
                    var found = list.FirstOrDefault(u => u.IdempotencyKey == request.IdempotencyKey.Trim());
                    if (found != null)
                    {
                        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
                        var samePayload =
                            found.UsageType == request.UsageType &&
                            found.Amount == request.Amount &&
                            found.Date == request.Date &&
                            found.StartTime == request.StartTime &&
                            found.EndTime == request.EndTime &&
                            string.Equals(found.Reason, normalizedReason, StringComparison.Ordinal);

                        if (!samePayload)
                            throw new InvalidOperationException("شناسه یکتای درخواست قبلاً با اطلاعات متفاوتی استفاده شده است.");

                        await _usageRepository.CommitTransactionAsync(cancellationToken);
                        return Map(found);
                    }
                }
            }

            bool autoApprove = request.UsageType switch
            {
                IncentiveLeaveUsageType.LateArrival => entitlement.AutoApproveLateArrival,
                IncentiveLeaveUsageType.EarlyDeparture => entitlement.AutoApproveEarlyDeparture,
                IncentiveLeaveUsageType.FullDayAbsence => false,
                _ => false
            };

            // Full-day requires approval
            if (request.UsageType == IncentiveLeaveUsageType.FullDayAbsence)
                autoApprove = false;

            var (periodStart, periodEnd) = GetPeriodWindow(entitlement.Period, request.Date, entitlement.EffectiveStartDate);

            // Pending requests reserve quota so multiple unreviewed requests cannot collectively exceed the allocation.
            decimal usedAmount = await _usageRepository.GetReservedAmountAsync(entitlement.Id, periodStart, periodEnd, cancellationToken);

            // For pending requests, also consider pending full-day? Keep simple: check approved used
            if (autoApprove)
            {
                if (usedAmount + request.Amount > entitlement.AllocatedAmount)
                    throw new InvalidOperationException("مقدار درخواستی از سهمیه باقی‌مانده بیشتر است.");
            }
            else
            {
                if (usedAmount + request.Amount > entitlement.AllocatedAmount)
                    throw new InvalidOperationException("مقدار درخواستی از سهمیه باقی‌مانده بیشتر است.");
            }

            var now = DateTime.UtcNow;
            var usage = new IncentiveLeaveUsage
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                EmployeeId = employeeId,
                EntitlementId = entitlement.Id,
                UsageType = request.UsageType,
                Amount = request.Amount,
                Date = request.Date,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                Status = autoApprove ? RequestStatus.Approved : RequestStatus.Pending,
                Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
                IdempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim(),
                CreatedAtUtc = now,
                CreatedByUserId = userId
            };

            if (autoApprove)
            {
                usage.ApprovedAt = now;
                usage.ApprovedBy = userId;
            }

            await _usageRepository.AddAsync(usage, cancellationToken);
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