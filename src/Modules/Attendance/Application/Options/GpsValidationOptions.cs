namespace AriaHR.Modules.Attendance.Application.Options;

public class GpsValidationOptions
{
    public const string SectionName = "Attendance:Gps";

    /// <summary>
    /// Absolute accuracy admission limit (metres). A reading whose reported accuracy is worse than this is
    /// rejected with LOCATION_ACCURACY_INSUFFICIENT so the employee can retry.
    /// This value is independent of any work location's allowed radius and must never be compared with it.
    /// Readings that pass this gate still carry their reported accuracy as an uncertainty radius into the
    /// three-way geofence decision (Inside / Uncertain / Outside).
    /// </summary>
    public double MaxGpsAccuracyInMeters { get; set; } = 100;

    /// <summary>
    /// Maximum accepted age of a location reading, measured against server UTC time.
    /// Stale readings are rejected with LOCATION_DATA_EXPIRED.
    /// </summary>
    public int MaxLocationAgeSeconds { get; set; } = 120;

    /// <summary>
    /// Allowed clock skew for a reading whose timestamp is slightly in the future.
    /// Readings further in the future are rejected with LOCATION_TIMESTAMP_INVALID.
    /// </summary>
    public int MaxFutureSkewSeconds { get; set; } = 30;
}
