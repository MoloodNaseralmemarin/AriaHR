using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Domain.Entities;

namespace AriaHR.Modules.Scheduling.Application.UseCases.ActivateShift;

public class ActivateShiftUseCase : IActivateShiftUseCase
{
    private readonly IShiftRepository _shiftRepository;

    public ActivateShiftUseCase(IShiftRepository shiftRepository)
    {
        _shiftRepository = shiftRepository ?? throw new ArgumentNullException(nameof(shiftRepository));
    }

    public async Task<ShiftDto> ExecuteAsync(
        Guid id,
        Guid userId,
        Guid targetOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("شناسه شیفت الزامی است.", nameof(id));
        }

        if (targetOrganizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.", nameof(targetOrganizationId));
        }

        var shift = await _shiftRepository.GetByIdAsync(id, cancellationToken);
        if (shift == null || shift.OrganizationId != targetOrganizationId)
        {
            throw new KeyNotFoundException("شیفت مورد نظر یافت نشد.");
        }

        if (!shift.IsActive)
        {
            shift.IsActive = true;
            shift.UpdatedAtUtc = DateTime.UtcNow;
            shift.UpdatedByUserId = userId;

            await _shiftRepository.UpdateAsync(shift, cancellationToken);
            await _shiftRepository.SaveChangesAsync(cancellationToken);
        }

        return new ShiftDto(
            shift.Id,
            shift.OrganizationId,
            shift.Name,
            shift.StartTime,
            shift.EndTime,
            shift.IsActive,
            shift.DeactivationReason,
            shift.DeactivatedAtUtc,
            shift.DeactivatedByUserId);
    }
}
