using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// GPS reading supplied by the client. Every value is treated as untrusted input and validated on the server.
/// </summary>
public sealed record AttendanceGpsInput(
    double? Latitude,
    double? Longitude,
    double? AccuracyInMeters,
    DateTime? LocationTimestampUtc);

/// <summary>
/// Outcome of a successful attendance authentication. It carries the server-resolved attendance method,
/// the work location that was used for the geofence decision and the measured facts, so callers never
/// have to re-derive or trust client supplied values.
/// </summary>
public sealed record AttendanceAuthenticationResult(
    AttendanceMethod AttendanceMethod,
    Guid WorkLocationId,
    string WorkLocationName,
    decimal AllowedRadiusInMeters,
    Guid? QrCodeId,
    bool IsQrVerified,
    GeofenceEvaluation Geofence,
    double GpsAccuracyInMeters,
    DateTime LocationTimestampUtc)
{
    public double DistanceInMeters => Geofence.DistanceInMeters;

    public bool IsWithinGeofence => Geofence.Outcome != GeofenceOutcome.Outside;

    /// <summary>
    /// Value persisted on <c>AttendanceRecord.Method</c>, keeping the existing reporting values.
    /// </summary>
    public string AttendanceRecordMethod => IsQrVerified ? "QRCode" : "GPS";
}
