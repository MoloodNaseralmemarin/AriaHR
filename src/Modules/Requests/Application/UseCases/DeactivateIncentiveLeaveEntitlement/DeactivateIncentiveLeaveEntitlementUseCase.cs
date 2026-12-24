using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;

namespace AriaHR.Modules.Requests.Application.UseCases.DeactivateIncentiveLeaveEntitlement;

public class DeactivateIncentiveLeaveEntitlementUseCase : IDeactivateIncentiveLeaveEntitlementUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _repository;

    public DeactivateIncentiveLeaveEntitlementUseCase(IIncentiveLeaveEntitlementRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<IncentiveLeaveEntitlementDto> ExecuteAsync(
        Guid id,
        string reason,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) throw new ArgumentException("شناسه الزامی است.", nameof(id));
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("دلیل غیرفعال‌سازی الزامی است.", nameof(reason));
        if (userId == Guid.Empty) throw new ArgumentException("شناسه کاربر الزامی است.", nameof(userId));

        var entity = await _repository.GetByIdAsync(id, cancellationToken);
        if (entity == null) throw new KeyNotFoundException("تخصیص مرخصی تشویقی یافت نشد.");

        if (!isSystemAdmin)
        {
            if (userOrganizationId == Guid.Empty || entity.OrganizationId != userOrganizationId)
                throw new UnauthorizedAccessException("این تخصیص متعلق به سازمان شما نمی‌باشد.");
        }

        entity.IsActive = false;
        entity.DeactivationReason = reason.Trim();
        entity.DeactivatedAtUtc = DateTime.UtcNow;
        entity.DeactivatedByUserId = userId;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        entity.UpdatedByUserId = userId;

        await _repository.UpdateAsync(entity, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return new IncentiveLeaveEntitlementDto
        {
            Id = entity.Id,
            OrganizationId = entity.OrganizationId,
            EmployeeId = entity.EmployeeId,
            Period = entity.Period,
            Unit = entity.Unit,
            AllocatedAmount = entity.AllocatedAmount,
            EffectiveStartDate = entity.EffectiveStartDate,
            ExpirationDate = entity.ExpirationDate,
            Description = entity.Description,
            IsActive = entity.IsActive,
            AutoApproveLateArrival = entity.AutoApproveLateArrival,
            AutoApproveEarlyDeparture = entity.AutoApproveEarlyDeparture,
            CreatedAtUtc = entity.CreatedAtUtc
        };
    }
}