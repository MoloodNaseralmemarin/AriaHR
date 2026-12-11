namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// The single server-side authority for attendance authentication.
/// The verification mode is always the one stored on the work location that the employee selected. There is no
/// center-level fallback and no automatic "nearest location" selection, so check-in, check-out and QR scans all
/// apply exactly the same rules and no endpoint can bypass GPS or QR validation.
/// </summary>
public interface IAttendanceAuthenticationService
{
    /// <param name="organizationId">Center that owns the authenticated employee (never taken from the request body).</param>
    /// <param name="workLocationId">
    /// Work location selected by the employee. Required: it is loaded, checked for ownership by
    /// <paramref name="organizationId"/> and for being active, and its own verification mode governs the request.
    /// </param>
    /// <param name="gps">Client GPS reading; validated for presence, ranges, accuracy, freshness and distance.</param>
    /// <param name="qrCodeToken">QR token; required for <c>QR_CODE_AND_GPS</c>, rejected for <c>GPS_ONLY</c>, and it must belong to the selected location.</param>
    /// <param name="nowUtc">Server UTC time used for QR expiry and freshness checks.</param>
    /// <param name="requireClientTimestamp">
    /// When true the client must supply a location timestamp (strict scan contract). When false, a missing
    /// timestamp is stamped with server time, preserving older check-in clients while still enforcing
    /// accuracy and the server-side geofence.
    /// </param>
    /// <exception cref="Exceptions.AttendanceScanException">Thrown with a stable error code when authentication fails.</exception>
    Task<AttendanceAuthenticationResult> AuthenticateAsync(
        Guid organizationId,
        Guid? workLocationId,
        AttendanceGpsInput gps,
        string? qrCodeToken,
        DateTime nowUtc,
        bool requireClientTimestamp = false,
        CancellationToken cancellationToken = default);
}
