using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Domain.Entities;

namespace AriaHR.Modules.Scheduling.Application.UseCases.UpdateShift;

public class UpdateShiftUseCase : IUpdateShiftUseCase
{
    private readonly IShiftRepository _shiftRepository;

    public UpdateShiftUseCase(IShiftRepository shiftRepository)
    {
        _shiftRepository = shiftRepository ?? throw new ArgumentNullException(nameof(shiftRepository));
    }

    public async Task<ShiftDto> ExecuteAsync(
        Guid id,
        UpdateShiftRequest request,
        Guid targetOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("شناسه شیفت الزامی است.", nameof(id));
        }

        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ArgumentException("نام شیفت الزامی است.", nameof(request));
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

        if (!string.Equals(shift.Name, request.Name.Trim(), StringComparison.Ordinal))
        {
            bool exists = await _shiftRepository.ExistsByNameAsync(request.Name.Trim(), targetOrganizationId, cancellationToken);
            if (exists)
            {
                throw new InvalidOperationException("شیفتی با این نام در این سازمان قبلاً ثبت شده است.");
            }
        }

        shift.Name = request.Name.Trim();
        shift.StartTime = request.StartTime;
        shift.EndTime = request.EndTime;
        shift.IsActive = request.IsActive;
        shift.UpdatedAtUtc = DateTime.UtcNow;

        await _shiftRepository.UpdateAsync(shift, cancellationToken);
        await _shiftRepository.SaveChangesAsync(cancellationToken);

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
