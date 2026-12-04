namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// The single server-side authority for attendance authentication.
/// The attendance method is resolved from the employee's own center and the same rules are applied to
/// check-in, check-out and QR scans, so no endpoint can be used to bypass GPS or QR validation.
/// </summary>
public interface IAttendanceAuthenticationService
{
    /// <param name="organizationId">Center that owns the authenticated employee (never taken from the request body).</param>
    /// <param name="gps">Client GPS reading; validated for presence, ranges, accuracy, freshness and distance.</param>
    /// <param name="qrCodeToken">QR token; required for <c>GpsAndQr</c> and rejected for <c>GpsOnly</c>.</param>
    /// <param name="nowUtc">Server UTC time used for QR expiry and freshness checks.</param>
    /// <param name="requireClientTimestamp">
    /// When true the client must supply a location timestamp (strict scan contract). When false, a missing
    /// timestamp is stamped with server time, preserving older check-in clients while still enforcing
    /// accuracy and the server-side geofence.
    /// </param>
    /// <exception cref="Exceptions.AttendanceScanException">Thrown with a stable error code when authentication fails.</exception>
    Task<AttendanceAuthenticationResult> AuthenticateAsync(
        Guid organizationId,
        AttendanceGpsInput gps,
        string? qrCodeToken,
        DateTime nowUtc,
        bool requireClientTimestamp = false,
        CancellationToken cancellationToken = default);
}
