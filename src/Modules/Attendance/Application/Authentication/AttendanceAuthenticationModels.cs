using AriaHR.Modules.Attendance.Application.Geofencing;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.Authentication;

/// <summary>
/// Everything one attendance registration attempt supplies. The organization id always comes from the
/// authenticated employee record, never from the request body.
/// </summary>
public sealed record AttendanceAuthenticationInput(
    Guid OrganizationId,
    decimal? Latitude,
    decimal? Longitude,
    double? GpsAccuracyInMeters,
    DateTime? LocationTimestampUtc,
    Guid? WorkLocationId,
    string? QrCodeToken,
    DateTime NowUtc,
    bool RequireLocationTimestamp = true);

/// <summary>
/// The authentication factors that were actually satisfied. Only a fully authenticated attempt
/// produces a result, so a caller can never persist attendance without it.
/// </summary>
public sealed record AttendanceAuthenticationResult(
    AttendanceMethod Method,
    WorkLocationDetailsDto WorkLocation,
    GpsReading Gps,
    GeofenceEvaluation Geofence,
    double DistanceInMeters,
    Guid? QrCodeId);
