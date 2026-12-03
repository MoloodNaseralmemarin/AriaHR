using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.Authentication;

public interface IAttendanceAuthenticationService
{
    /// <summary>
    /// Resolves the attendance method from the employee's center and enforces it: GPS_ONLY requires a
    /// validated GPS reading inside the work location radius and rejects QR authentication, while
    /// GPS_AND_QR requires both a validated GPS reading and a valid QR code of the same center.
    /// Failures are raised as <see cref="Exceptions.AttendanceScanException"/> with a stable error code.
    /// </summary>
    Task<AttendanceAuthenticationResult> AuthenticateAsync(
        AttendanceAuthenticationInput input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Read-only work location lookup used when an already recorded attendance attempt is replayed.
    /// </summary>
    Task<WorkLocationDetailsDto?> GetWorkLocationAsync(
        Guid workLocationId,
        CancellationToken cancellationToken = default);
}
