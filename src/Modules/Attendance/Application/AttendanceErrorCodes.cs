namespace AriaHR.Modules.Attendance.Application;

/// <summary>
/// Stable attendance error codes. Existing codes are reused instead of introducing aliases:
/// GPS validation is reported through the <c>LOCATION_*</c> family, an unsupported verification mode
/// through <c>ATTENDANCE_METHOD_INVALID</c>, and a repeated request through <c>DUPLICATE_ATTENDANCE</c>.
/// </summary>
public static class AttendanceErrorCodes
{
    public const string AttendanceRegistered = "ATTENDANCE_REGISTERED";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string QrCodeInvalid = "QR_CODE_INVALID";
    public const string QrCodeRequired = "QR_CODE_REQUIRED";
    public const string QrCodeNotAllowed = "QR_CODE_NOT_ALLOWED";
    public const string QrCodeExpired = "QR_CODE_EXPIRED";
    public const string QrCodeDisabled = "QR_CODE_DISABLED";

    /// <summary>The QR token is valid but belongs to a work location other than the selected one.</summary>
    public const string QrCodeLocationMismatch = "QR_LOCATION_MISMATCH";

    public const string WorkLocationNotFound = "WORK_LOCATION_NOT_FOUND";
    public const string WorkLocationInactive = "WORK_LOCATION_INACTIVE";

    /// <summary>No <c>workLocationId</c> was supplied for an attendance request that needs one.</summary>
    public const string WorkLocationRequired = "WORK_LOCATION_REQUIRED";

    /// <summary>The selected work location belongs to another center, so the employee may not use it.</summary>
    public const string WorkLocationAccessDenied = "WORK_LOCATION_ACCESS_DENIED";

    /// <summary>The request names a different work location than the one bound to the open attendance record.</summary>
    public const string WorkLocationMismatch = "WORK_LOCATION_MISMATCH";

    public const string EmployeeNotFound = "EMPLOYEE_NOT_FOUND";
    public const string EmployeeNotAuthorized = "EMPLOYEE_NOT_AUTHORIZED";
    public const string LocationUnavailable = "LOCATION_UNAVAILABLE";
    public const string LocationCoordinatesInvalid = "LOCATION_COORDINATES_INVALID";
    public const string LocationAccuracyInsufficient = "LOCATION_ACCURACY_INSUFFICIENT";
    public const string LocationDataExpired = "LOCATION_DATA_EXPIRED";
    public const string LocationTimestampInvalid = "LOCATION_TIMESTAMP_INVALID";
    public const string OutsideAllowedRadius = "OUTSIDE_ALLOWED_RADIUS";
    public const string ShiftValidationFailed = "SHIFT_VALIDATION_FAILED";
    public const string DuplicateAttendance = "DUPLICATE_ATTENDANCE";
    public const string InvalidAttendanceAction = "INVALID_ATTENDANCE_ACTION";
    public const string IdempotencyKeyReused = "IDEMPOTENCY_KEY_REUSED";

    public const string DeviceRequired = "DEVICE_REQUIRED";
    public const string DeviceNotTrusted = "DEVICE_NOT_TRUSTED";
    public const string DeviceRevoked = "DEVICE_REVOKED";
    public const string DeviceAlreadyBound = "DEVICE_ALREADY_BOUND";
    public const string DeviceMismatch = "DEVICE_MISMATCH";
    public const string ChallengeInvalid = "CHALLENGE_INVALID";
    public const string SignatureInvalid = "SIGNATURE_INVALID";
    public const string DeviceSignatureInvalid = "DEVICE_SIGNATURE_INVALID";
    public const string TrustedDeviceRequired = "TRUSTED_DEVICE_REQUIRED";
    public const string DeviceChangePending = "DEVICE_CHANGE_PENDING";

    /// <summary>The work location has no supported verification mode (<c>GPS_ONLY</c> / <c>QR_CODE_AND_GPS</c>).</summary>
    public const string AttendanceMethodInvalid = "ATTENDANCE_METHOD_INVALID";

    public const string DeviceNotRegistered = "DeviceNotRegistered";
    public const string DeviceReplacementPending = "DeviceReplacementPending";
    public const string DeviceReplacementRequestAlreadyExists = "DeviceReplacementRequestAlreadyExists";
    public const string DeviceReplacementRequestNotFound = "DeviceReplacementRequestNotFound";
    public const string DeviceReplacementRequestAlreadyProcessed = "DeviceReplacementRequestAlreadyProcessed";
    public const string DeviceReplacementUnauthorized = "DeviceReplacementUnauthorized";
    public const string DeviceProofInvalid = "DeviceProofInvalid";
    public const string DeviceRegistrationFailed = "DeviceRegistrationFailed";
}
