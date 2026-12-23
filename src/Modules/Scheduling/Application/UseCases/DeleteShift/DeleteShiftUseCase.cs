using AriaHR.Modules.Scheduling.Application.Repositories;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Scheduling.Application.UseCases.DeleteShift;

public class DeleteShiftUseCase : IDeleteShiftUseCase
{
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<DeleteShiftUseCase>? _logger;

    public DeleteShiftUseCase(
        IShiftRepository shiftRepository,
        ILogger<DeleteShiftUseCase>? logger = null)
    {
        _shiftRepository = shiftRepository ?? throw new ArgumentNullException(nameof(shiftRepository));
        _logger = logger;
    }

    public async Task ExecuteAsync(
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

        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        var shift = await _shiftRepository.GetByIdAsync(id, cancellationToken);
        if (shift == null || shift.OrganizationId != targetOrganizationId)
        {
            throw new KeyNotFoundException("شیفت مورد نظر یافت نشد.");
        }

        bool hasAssignments = await _shiftRepository.HasNonDeletedAssignmentsAsync(shift.Id, cancellationToken);
        if (hasAssignments)
        {
            throw new InvalidOperationException(
                "این شیفت دارای تخصیص کارمند است و تا زمانی که تخصیص‌های آن حذف نشده‌اند قابل حذف نیست.");
        }

        DateTime now = DateTime.UtcNow;

        // Soft delete keeps the row (and any historical references) intact while hiding it from normal queries.
        shift.IsDeleted = true;
        shift.IsActive = false;
        shift.DeletedAtUtc = now;
        shift.DeletedByUserId = userId;
        shift.UpdatedAtUtc = now;
        shift.UpdatedByUserId = userId;

        await _shiftRepository.UpdateAsync(shift, cancellationToken);
        await _shiftRepository.SaveChangesAsync(cancellationToken);

        _logger?.LogInformation(
            "Shift soft-deleted: ShiftId={ShiftId} OrganizationId={OrganizationId} DeletedByUserId={DeletedByUserId}",
            shift.Id,
            shift.OrganizationId,
            userId);
    }
}
