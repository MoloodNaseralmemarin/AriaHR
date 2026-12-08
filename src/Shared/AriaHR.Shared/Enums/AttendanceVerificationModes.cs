namespace AriaHR.Shared.Enums;

/// <summary>
/// Canonical names of the attendance verification modes. The mode is configured per work location and is
/// persisted through the numeric <see cref="AttendanceMethod"/> values, so those values must never change.
/// </summary>
public static class AttendanceVerificationModes
{
    public const string GpsOnlyName = "GPS_ONLY";
    public const string QrCodeAndGpsName = "QR_CODE_AND_GPS";

    /// <summary>
    /// Only the two supported modes are valid. Anything else is an unsupported configuration and must be
    /// rejected instead of being silently treated as "no checks required".
    /// </summary>
    public static bool IsSupported(AttendanceMethod mode)
    {
        return mode == AttendanceMethod.GpsOnly || mode == AttendanceMethod.GpsAndQr;
    }

    public static string ToApiName(AttendanceMethod mode)
    {
        return mode == AttendanceMethod.GpsAndQr ? QrCodeAndGpsName : GpsOnlyName;
    }

    /// <summary>
    /// Accepts the API names (<c>GPS_ONLY</c>, <c>QR_CODE_AND_GPS</c>) as well as the CLR enum names
    /// (<c>GpsOnly</c>, <c>GpsAndQr</c>) so existing clients keep working.
    /// </summary>
    public static bool TryParse(string? value, out AttendanceMethod mode)
    {
        mode = AttendanceMethod.GpsOnly;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string normalized = value
            .Trim()
            .Replace("_", string.Empty)
            .Replace("-", string.Empty)
            .Replace(" ", string.Empty)
            .ToUpperInvariant();

        switch (normalized)
        {
            case "GPSONLY":
                mode = AttendanceMethod.GpsOnly;
                return true;

            case "QRCODEANDGPS":
            case "GPSANDQR":
                mode = AttendanceMethod.GpsAndQr;
                return true;

            default:
                return false;
        }
    }
}
