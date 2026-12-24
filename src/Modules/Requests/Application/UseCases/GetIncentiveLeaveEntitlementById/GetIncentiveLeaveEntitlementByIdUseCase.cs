using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;

namespace AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlementById;

public class GetIncentiveLeaveEntitlementByIdUseCase : IGetIncentiveLeaveEntitlementByIdUseCase
{
    private readonly IIncentiveLeaveEntitlementRepository _repository;

    public GetIncentiveLeaveEntitlementByIdUseCase(IIncentiveLeaveEntitlementRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<IncentiveLeaveEntitlementDto?> ExecuteAsync(
        Guid id,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        var entity = await _repository.GetByIdAsync(id, cancellationToken);
        if (entity == null) return null;

        if (!isSystemAdmin)
        {
            if (userOrganizationId == Guid.Empty || entity.OrganizationId != userOrganizationId)
                throw new UnauthorizedAccessException("این تخصیص متعلق به سازمان شما نمی‌باشد.");
        }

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