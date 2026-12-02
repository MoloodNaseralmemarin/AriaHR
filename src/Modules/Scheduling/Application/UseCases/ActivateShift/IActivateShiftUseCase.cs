using AriaHR.Modules.Scheduling.Application.DTOs;

namespace AriaHR.Modules.Scheduling.Application.UseCases.ActivateShift;

public interface IActivateShiftUseCase
{
    Task<ShiftDto> ExecuteAsync(
        Guid id,
        Guid userId,
        Guid targetOrganizationId,
        CancellationToken cancellationToken = default);
}
