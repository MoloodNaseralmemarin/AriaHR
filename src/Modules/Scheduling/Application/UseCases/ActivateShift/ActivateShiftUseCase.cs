using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.Mappings;
using AriaHR.Modules.Scheduling.Application.Repositories;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Scheduling.Application.UseCases.ActivateShift;

public class ActivateShiftUseCase : IActivateShiftUseCase
{
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<ActivateShiftUseCase>? _logger;

    public ActivateShiftUseCase(
        IShiftRepository shiftRepository,
        ILogger<ActivateShiftUseCase>? logger = null)
    {
        _shiftRepository = shiftRepository ?? throw new ArgumentNullException(nameof(shiftRepository));
        _logger = logger;
    }

    public async Task<ShiftDto> ExecuteAsync(
        Guid id,
        Guid userId,
        Guid targetOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("شناسه شیفت الزامی است.");
        }

        if (targetOrganizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.");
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

            _logger?.LogInformation(
                "Shift activated: ShiftId={ShiftId} OrganizationId={OrganizationId} ActivatedByUserId={ActivatedByUserId}",
                shift.Id,
                shift.OrganizationId,
                userId);
        }

        return shift.ToDto();
    }
}
