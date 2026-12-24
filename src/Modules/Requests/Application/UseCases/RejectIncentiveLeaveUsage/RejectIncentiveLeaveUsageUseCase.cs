using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.UseCases.RejectIncentiveLeaveUsage;

public class RejectIncentiveLeaveUsageUseCase : IRejectIncentiveLeaveUsageUseCase
{
    private readonly IIncentiveLeaveUsageRepository _usageRepository;

    public RejectIncentiveLeaveUsageUseCase(IIncentiveLeaveUsageRepository usageRepository)
    {
        _usageRepository = usageRepository ?? throw new ArgumentNullException(nameof(usageRepository));
    }

    public async Task<IncentiveLeaveUsageDto> ExecuteAsync(
        Guid id,
        string reason,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) throw new ArgumentException("شناسه الزامی است.", nameof(id));
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("علت رد الزامی است.", nameof(reason));
        if (userId == Guid.Empty) throw new ArgumentException("شناسه کاربر الزامی است.", nameof(userId));

        var usage = await _usageRepository.GetByIdAsync(id, cancellationToken);
        if (usage == null) throw new KeyNotFoundException("استفاده مرخصی تشویقی یافت نشد.");

        if (!isSystemAdmin)
        {
            if (userOrganizationId == Guid.Empty || usage.OrganizationId != userOrganizationId)
                throw new UnauthorizedAccessException("این درخواست متعلق به سازمان شما نمی‌باشد.");
        }

        if (usage.Status != RequestStatus.Pending)
            throw new InvalidOperationException("تنها درخواست‌های در انتظار قابل رد می‌باشند.");

        var now = DateTime.UtcNow;
        usage.Status = RequestStatus.Rejected;
        usage.RejectedReason = reason.Trim();
        usage.UpdatedAtUtc = now;
        usage.UpdatedByUserId = userId;

        await _usageRepository.UpdateAsync(usage, cancellationToken);
        await _usageRepository.SaveChangesAsync(cancellationToken);

        return new IncentiveLeaveUsageDto
        {
            Id = usage.Id,
            OrganizationId = usage.OrganizationId,
            EmployeeId = usage.EmployeeId,
            EntitlementId = usage.EntitlementId,
            UsageType = usage.UsageType,
            Amount = usage.Amount,
            Date = usage.Date,
            StartTime = usage.StartTime,
            EndTime = usage.EndTime,
            Status = usage.Status,
            Reason = usage.Reason,
            RejectedReason = usage.RejectedReason,
            ApprovedAt = usage.ApprovedAt,
            ApprovedBy = usage.ApprovedBy,
            CreatedAtUtc = usage.CreatedAtUtc
        };
    }
}