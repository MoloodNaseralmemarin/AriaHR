namespace AriaHR.Shared.Services;

/// <summary>
/// A database transaction scope shared by the Identity and Attendance contexts.
/// </summary>
public interface IAttendanceTransactionScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Starts a transaction that covers both device binding (Identity) and attendance persistence,
/// so the first check-in and the device binding commit or roll back together.
/// </summary>
public interface IAttendanceTransactionCoordinator
{
    Task<IAttendanceTransactionScope> BeginAsync(CancellationToken cancellationToken = default);
}
