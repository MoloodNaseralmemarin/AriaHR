using AriaHR.Modules.Scheduling.Application.DTOs;

namespace AriaHR.Modules.Scheduling.Application.UseCases.UpdateShift;

public interface IUpdateShiftUseCase
{
    Task<ShiftDto> ExecuteAsync(
        Guid id,
        UpdateShiftRequest request,
        Guid targetOrganizationId,
        Guid? updatedByUserId = null,
        CancellationToken cancellationToken = default);
}
