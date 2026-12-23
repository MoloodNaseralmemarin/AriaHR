using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.Mappings;
using AriaHR.Modules.Scheduling.Application.Repositories;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Scheduling.Application.UseCases.DeactivateShift;

public class DeactivateShiftUseCase : IDeactivateShiftUseCase
{
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<DeactivateShiftUseCase>? _logger;

    public DeactivateShiftUseCase(
        IShiftRepository shiftRepository,
        ILogger<DeactivateShiftUseCase>? logger = null)
    {
        _shiftRepository = shiftRepository ?? throw new ArgumentNullException(nameof(shiftRepository));
        _logger = logger;
    }

    public async Task<ShiftDto> ExecuteAsync(
        Guid id,
        string reason,
        Guid userId,
        Guid targetOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("شناسه شیفت الزامی است.");
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
        {
            throw new ArgumentException("دلیل غیرفعال‌سازی شیفت الزامی است.");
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

        if (shift.IsActive)
        {
            DateTime now = DateTime.UtcNow;

            shift.IsActive = false;
            shift.DeactivationReason = reason.Trim();
            shift.DeactivatedAtUtc = now;
            shift.DeactivatedByUserId = userId;
            shift.UpdatedAtUtc = now;
            shift.UpdatedByUserId = userId;

            await _shiftRepository.UpdateAsync(shift, cancellationToken);
            await _shiftRepository.SaveChangesAsync(cancellationToken);

            _logger?.LogInformation(
                "Shift deactivated: ShiftId={ShiftId} OrganizationId={OrganizationId} DeactivatedByUserId={DeactivatedByUserId}",
                shift.Id,
                shift.OrganizationId,
                userId);
        }

        return shift.ToDto();
    }
}
