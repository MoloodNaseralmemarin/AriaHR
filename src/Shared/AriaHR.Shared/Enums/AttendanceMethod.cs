namespace AriaHR.Shared.Enums;

/// <summary>
/// Attendance authentication method configured independently for every center.
/// It is always resolved on the server from the employee's assigned center; the value sent by the
/// client is never trusted.
/// </summary>
public enum AttendanceMethod
{
    /// <summary>
    /// GPS_ONLY — attendance requires a validated GPS reading inside the work location radius.
    /// QR code authentication is not allowed for this center.
    /// </summary>
    GpsOnly = 1,

    /// <summary>
    /// GPS_AND_QR — attendance requires both a validated GPS reading inside the work location radius
    /// and a valid, unexpired QR code that belongs to the employee's own center.
    /// Neither authentication factor is sufficient on its own.
    /// </summary>
    GpsAndQr = 2
}
