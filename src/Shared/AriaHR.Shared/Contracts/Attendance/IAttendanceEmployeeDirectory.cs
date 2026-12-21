namespace AriaHR.Shared.Contracts.Attendance;

/// <summary>
/// Resolves employees to their identity users for reminder delivery and scoping.
/// </summary>
public interface IAttendanceEmployeeDirectory
{
    Task<Guid?> GetUserIdForEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, Guid>> GetUserIdsForEmployeesAsync(
        IEnumerable<Guid> employeeIds,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetUserIdForManagerAsync(Guid managerUserId, CancellationToken cancellationToken = default);
}
