using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.Mappings;
using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Application.Shifts;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Scheduling.Application.UseCases.UpdateShift;

public class UpdateShiftUseCase : IUpdateShiftUseCase
{
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<UpdateShiftUseCase>? _logger;

    public UpdateShiftUseCase(
        IShiftRepository shiftRepository,
        ILogger<UpdateShiftUseCase>? logger = null)
    {
        _shiftRepository = shiftRepository ?? throw new ArgumentNullException(nameof(shiftRepository));
        _logger = logger;
    }

    public async Task<ShiftDto> ExecuteAsync(
        Guid id,
        UpdateShiftRequest request,
        Guid targetOrganizationId,
        Guid? updatedByUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("شناسه شیفت الزامی است.");
        }

        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (targetOrganizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.");
        }

        ShiftTimeRules.ValidateNameAndTimes(request.Name, request.StartTime, request.EndTime);

        var shift = await _shiftRepository.GetByIdAsync(id, cancellationToken);
        if (shift == null || shift.OrganizationId != targetOrganizationId)
        {
            throw new KeyNotFoundException("شیفت مورد نظر یافت نشد.");
        }

        string normalizedName = request.Name.Trim();

        bool exists = await _shiftRepository.ExistsByNameAsync(
            normalizedName,
            targetOrganizationId,
            excludeShiftId: shift.Id,
            cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("شیفتی با این نام در این سازمان قبلاً ثبت شده است.");
        }

        DateTime now = DateTime.UtcNow;
        bool wasActive = shift.IsActive;

        shift.Name = normalizedName;
        shift.StartTime = request.StartTime;
        shift.EndTime = request.EndTime;
        shift.IsActive = request.IsActive;

        if (wasActive && !request.IsActive)
        {
            shift.DeactivatedAtUtc = now;
            shift.DeactivatedByUserId = updatedByUserId;
        }

        shift.UpdatedAtUtc = now;
        shift.UpdatedByUserId = updatedByUserId;

        await _shiftRepository.UpdateAsync(shift, cancellationToken);
        await _shiftRepository.SaveChangesAsync(cancellationToken);

        _logger?.LogInformation(
            "Shift updated: ShiftId={ShiftId} OrganizationId={OrganizationId} UpdatedByUserId={UpdatedByUserId} IsActive={IsActive}",
            shift.Id,
            shift.OrganizationId,
            updatedByUserId,
            shift.IsActive);

        return shift.ToDto();
    }
}
