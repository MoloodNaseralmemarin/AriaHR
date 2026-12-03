using AriaHR.Modules.Attendance.Application.Geofencing;

namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// Raw GPS input a client submitted for an attendance registration. Every value is unverified and is
/// validated on the server before it can be used.
/// </summary>
public readonly record struct GpsReadingInput(
    decimal? Latitude,
    decimal? Longitude,
    double? AccuracyInMeters,
    DateTime? LocationTimestampUtc);

/// <summary>
/// A GPS reading that passed the coordinate, accuracy and freshness gates.
/// </summary>
public readonly record struct GpsReading(
    double Latitude,
    double Longitude,
    DateTime LocationTimestampUtc,
    double AccuracyInMeters);

/// <summary>
/// Result of server-side GPS validation: the admitted reading, the measured distance to the work
/// location and the uncertainty-aware geofence decision.
/// </summary>
public sealed record GpsValidationResult(
    GpsReading Reading,
    double DistanceInMeters,
    GeofenceEvaluation Geofence);
