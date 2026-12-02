using AriaHR.Modules.Scheduling.Application.DTOs;

namespace AriaHR.Modules.Scheduling.Application.UseCases.DeactivateShift;

public interface IDeactivateShiftUseCase
{
    Task<ShiftDto> ExecuteAsync(
        Guid id,
        string reason,
        Guid userId,
        Guid targetOrganizationId,
        CancellationToken cancellationToken = default);
}
