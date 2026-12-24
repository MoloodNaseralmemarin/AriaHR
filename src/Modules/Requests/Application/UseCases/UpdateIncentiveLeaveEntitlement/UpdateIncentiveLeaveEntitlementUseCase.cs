using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.UseCases.UpdateIncentiveLeaveEntitlement;

public class UpdateIncentiveLeaveEntitlementUseCase : IUpdateIncentiveLeaveEntitlementUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _repository;

    public UpdateIncentiveLeaveEntitlementUseCase(IIncentiveLeaveEntitlementRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<IncentiveLeaveEntitlementDto> ExecuteAsync(
        Guid id,
        UpdateIncentiveLeaveEntitlementRequest request,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty) throw new ArgumentException("شناسه الزامی است.", nameof(id));
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (userId == Guid.Empty) throw new ArgumentException("شناسه کاربر الزامی است.", nameof(userId));

        var entity = await _repository.GetByIdAsync(id, cancellationToken);
        if (entity == null) throw new KeyNotFoundException("تخصیص مرخصی تشویقی یافت نشد.");

        if (!isSystemAdmin)
        {
            if (userOrganizationId == Guid.Empty || entity.OrganizationId != userOrganizationId)
                throw new UnauthorizedAccessException("این تخصیص متعلق به سازمان شما نمی‌باشد.");
        }

        if (request.Period.HasValue) entity.Period = request.Period.Value;
        if (request.Unit.HasValue) entity.Unit = request.Unit.Value;
        if (request.AllocatedAmount.HasValue)
        {
            if (request.AllocatedAmount.Value <= 0) throw new ArgumentException("مقدار تخصیص یافته باید بزرگتر از صفر باشد.");
            entity.AllocatedAmount = request.AllocatedAmount.Value;
        }
        if (request.EffectiveStartDate.HasValue) entity.EffectiveStartDate = request.EffectiveStartDate.Value;
        if (request.ExpirationDate.HasValue) entity.ExpirationDate = request.ExpirationDate;
        if (request.Description != null) entity.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (request.IsActive.HasValue) entity.IsActive = request.IsActive.Value;
        if (request.AutoApproveLateArrival.HasValue) entity.AutoApproveLateArrival = request.AutoApproveLateArrival.Value;
        if (request.AutoApproveEarlyDeparture.HasValue) entity.AutoApproveEarlyDeparture = request.AutoApproveEarlyDeparture.Value;

        if (entity.ExpirationDate.HasValue && entity.ExpirationDate.Value < entity.EffectiveStartDate)
            throw new ArgumentException("تاریخ انقضا نمی‌تواند قبل از تاریخ شروع باشد.");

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