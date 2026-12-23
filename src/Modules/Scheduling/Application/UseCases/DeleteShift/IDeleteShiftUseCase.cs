namespace AriaHR.Modules.Scheduling.Application.UseCases.DeleteShift;

public interface IDeleteShiftUseCase
{
    Task ExecuteAsync(
        Guid id,
        Guid userId,
        Guid targetOrganizationId,
        CancellationToken cancellationToken = default);
}
