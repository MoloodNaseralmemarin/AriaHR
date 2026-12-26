namespace AriaHR.Modules.Attendance.Application.DTOs;

public class AttendanceScanData
{
    public Guid? AttendanceId { get; set; }
    public Guid? WorkLocationId { get; set; }
    public string? WorkLocationName { get; set; }
    public string? AttendanceAction { get; set; }

    /// <summary>
    /// Attendance method resolved by the server from the employee's center: GpsOnly or GpsAndQr.
    /// </summary>
    public string? AttendanceMethod { get; set; }

    /// <summary>True when a QR code was part of the successful authentication.</summary>
    public bool? QrCodeVerified { get; set; }

    public decimal? DistanceInMeters { get; set; }
    public decimal? AllowedRadiusInMeters { get; set; }
    public double? GpsAccuracyInMeters { get; set; }

    /// <summary>
    /// One of Inside, Uncertain or Outside. Additive; may be null on older code paths and replays.
    /// Uncertain means the reported GPS accuracy cannot prove that the reading is inside or outside.
    /// </summary>
    public string? GeofenceOutcome { get; set; }

    public DateTime? RegisteredAtUtc { get; set; }
    public string? AttendanceStatus { get; set; }

    /// <summary>
    /// Actual attendance duration in seconds once the record is complete, preserving sub-minute precision.
    /// Null on check-in and on incomplete records.
    /// </summary>
    public double? DurationSeconds { get; set; }

    public bool? IsLate { get; set; }
    public bool? IsEarlyDeparture { get; set; }
    public string? ShiftName { get; set; }
    public bool IsReplay { get; set; }
}

/// <summary>
/// Consistent response envelope for the QR + GPS attendance scan endpoint.
/// </summary>
public class AttendanceScanResponse
{
    public bool Success { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public AttendanceScanData? Data { get; set; }

    public static AttendanceScanResponse Ok(string code, string message, AttendanceScanData? data = null)
    {
        return new AttendanceScanResponse
        {
            Success = true,
            Code = code,
            Message = message,
            Data = data
        };
    }

    public static AttendanceScanResponse Fail(string code, string message, AttendanceScanData? data = null)
    {
        return new AttendanceScanResponse
        {
            Success = false,
            Code = code,
            Message = message,
            Data = data
        };
    }
}
