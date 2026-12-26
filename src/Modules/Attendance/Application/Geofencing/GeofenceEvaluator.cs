namespace AriaHR.Modules.Attendance.Application.Geofencing;

public enum GeofenceOutcome
{
    Inside,
    Uncertain,
    Outside
}

public readonly record struct GeofenceEvaluation(
    double DistanceInMeters,
    double GpsAccuracyInMeters,
    double AllowedRadiusInMeters,
    GeofenceOutcome Outcome);

/// <summary>
/// Server-side geofence membership decision with an explicit three-way outcome.
/// The reported GPS accuracy is the symmetric uncertainty radius around the measured position, so the true
/// position is assumed to be between distance - accuracy and distance + accuracy.
/// - Inside: the whole uncertainty interval is inside the allowed radius (distance + accuracy &lt;= radius).
/// - Outside: the whole uncertainty interval is outside the allowed radius (distance - accuracy &gt; radius).
/// - Uncertain: the uncertainty interval crosses the boundary; the reading cannot prove presence.
/// Accuracy never enlarges the radius, is never capped into a radius buffer and is never used as the radius.
/// </summary>
public static class GeofenceEvaluator
{
    public static GeofenceEvaluation Evaluate(
        double distanceInMeters,
        double gpsAccuracyInMeters,
        double allowedRadiusInMeters)
    {
        ValidateNonNegativeFinite(distanceInMeters, nameof(distanceInMeters));
        ValidateNonNegativeFinite(gpsAccuracyInMeters, nameof(gpsAccuracyInMeters));
        ValidateNonNegativeFinite(allowedRadiusInMeters, nameof(allowedRadiusInMeters));

        GeofenceOutcome outcome;

        if (distanceInMeters <= allowedRadiusInMeters)
        {
            // The measured point is inside. It is only definitely inside when the worst case
            // (measured distance plus the accuracy radius) still stays inside the allowed radius.
            outcome = distanceInMeters + gpsAccuracyInMeters <= allowedRadiusInMeters
                ? GeofenceOutcome.Inside
                : GeofenceOutcome.Uncertain;
        }
        else
        {
            // The measured point is outside. It is only definitely outside when the best case
            // (measured distance minus the accuracy radius) is still outside the allowed radius.
            outcome = distanceInMeters - gpsAccuracyInMeters > allowedRadiusInMeters
                ? GeofenceOutcome.Outside
                : GeofenceOutcome.Uncertain;
        }

        return new GeofenceEvaluation(
            distanceInMeters,
            gpsAccuracyInMeters,
            allowedRadiusInMeters,
            outcome);
    }

    private static void ValidateNonNegativeFinite(double value, string parameterName)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                "Value must be a finite non-negative number.");
        }
    }
}
