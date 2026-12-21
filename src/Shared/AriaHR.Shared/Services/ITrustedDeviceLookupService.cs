namespace AriaHR.Shared.Services;

/// <summary>
/// Data needed to create the first (active) device binding when an employee checks in for the first time.
/// It is produced only after a valid, single-use server challenge is verified with the device public key.
/// </summary>
public sealed record PendingDeviceBinding(
    string PublicKey,
    string KeyAlgorithm,
    string PublicKeyThumbprint,
    string DeviceIdentifierHash,
    string Platform,
    string? DeviceName);

/// <summary>
/// Result of verifying or binding an attendance request against a device.
/// </summary>
public sealed record TrustedDeviceAuthResult(
    bool IsValid,
    Guid? TrustedDeviceId = null,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    PendingDeviceBinding? PendingBinding = null,
    bool RequiresBinding = false,
    int StatusCode = 403);

/// <summary>
/// Cross-module contract used by Attendance to verify that a request comes from the employee's
/// registered device, and to create the automatic binding on first use. Implemented in Identity.
/// </summary>
public interface ITrustedDeviceLookupService
{
    /// <summary>
    /// Validates the device identifier, single-use challenge and signature. When no active device
    /// is bound to the employee yet, returns <see cref="TrustedDeviceAuthResult.RequiresBinding"/>
    /// with the pending binding data. Does not create the device.
    /// </summary>
    Task<TrustedDeviceAuthResult> VerifyAttendanceDeviceAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        string deviceIdentifier,
        Guid challengeId,
        string signature,
        string attendanceAction,
        Guid? openAttendanceTrustedDeviceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the active device binding for an employee or returns the existing one. Must be called
    /// inside the attendance transaction so binding and the attendance record commit or roll back together.
    /// </summary>
    Task<TrustedDeviceAuthResult> BindAttendanceDeviceAsync(
        Guid userId,
        Guid employeeId,
        Guid organizationId,
        PendingDeviceBinding pendingBinding,
        CancellationToken cancellationToken = default);
}
