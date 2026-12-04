namespace AriaHR.Shared.Enums;

/// <summary>
/// Attendance authentication method configured per center (organization).
/// Numeric values are persisted, so they must never be renumbered.
/// QR authentication alone is never sufficient: every method validates GPS on the server.
/// </summary>
public enum AttendanceMethod
{
    /// <summary>
    /// Attendance requires a valid GPS fix inside the allowed radius of one of the center's work locations.
    /// No QR code and no camera are involved.
    /// </summary>
    GpsOnly = 1,

    /// <summary>
    /// Attendance requires a valid GPS fix inside the allowed radius <em>and</em> a valid QR code
    /// belonging to the employee's own center. Both are enforced on the server.
    /// </summary>
    GpsAndQr = 2
}
