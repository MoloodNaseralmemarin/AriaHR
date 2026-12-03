using AriaHR.Modules.Attendance.Application.Geofencing;

namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Builds the diagnostic payload that accompanies attendance authentication failures.
/// It only carries derived facts (distance, radius, accuracy) and never raw coordinates.
/// </summary>
public static class AttendanceScanDataFactory
{
    public static AttendanceScanData BuildLocationData(
        Guid workLocationId,
        string workLocationName,
        decimal allowedRadiusInMeters,
        double? distanceMeters = null,
        double? gpsAccuracy = null,
        GeofenceEvaluation? geofence = null)
    {
        return new AttendanceScanData
        {
            WorkLocationId = workLocationId,
            WorkLocationName = workLocationName,
            AllowedRadiusInMeters = allowedRadiusInMeters,
            DistanceInMeters = ToMeters(distanceMeters),
            GpsAccuracyInMeters = gpsAccuracy,
            EffectiveDistanceMeters = ToMeters(geofence?.EffectiveDistanceInMeters),
            UncertaintyCreditMeters = geofence?.UncertaintyCreditMeters,
            GeofenceOutcome = geofence?.Outcome.ToString()
        };
    }

    public static decimal? ToMeters(double? value)
    {
        return value.HasValue
            ? Math.Round((decimal)value.Value, 1, MidpointRounding.AwayFromZero)
            : null;
    }
}
