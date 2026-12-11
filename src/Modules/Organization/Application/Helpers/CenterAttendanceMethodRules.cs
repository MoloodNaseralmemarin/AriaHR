using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.Helpers;

/// <summary>
/// Attendance verification rules. The verification mode is configured on each work location, so these helpers
/// read work locations only. The legacy center-level setting is administrative metadata and never decides how
/// attendance is verified.
/// </summary>
public static class CenterAttendanceMethodRules
{
    public static void EnsureSupported(AttendanceMethod attendanceMethod)
    {
        if (attendanceMethod != AttendanceMethod.GpsOnly && attendanceMethod != AttendanceMethod.GpsAndQr)
        {
            throw new ArgumentException("روش احراز هویت حضور نامعتبر است.", nameof(attendanceMethod));
        }
    }

    /// <summary>
    /// A work location that authenticates attendance with GPS + QR must be able to produce a valid QR code,
    /// otherwise its employees could never register attendance.
    /// </summary>
    public static bool IsQrReady(WorkLocation workLocation)
    {
        return !workLocation.IsDeleted &&
               workLocation.QrCodeEnabled &&
               !string.IsNullOrWhiteSpace(workLocation.QrCodeIdentifier);
    }

    public static bool HasQrReadyWorkLocation(IEnumerable<WorkLocation> workLocations)
    {
        return workLocations.Any(location =>
            location.IsActive &&
            location.AttendanceVerificationMode == AttendanceMethod.GpsAndQr &&
            IsQrReady(location));
    }

    /// <summary>
    /// Before a center is activated, every active work location that requires QR_CODE_AND_GPS must have a usable
    /// QR configuration. Work locations that use GPS_ONLY need no QR configuration.
    /// </summary>
    public static void EnsureWorkLocationQrConfigurationIsReady(IEnumerable<WorkLocation> workLocations)
    {
        bool anyQrRequiredLocation = workLocations.Any(location =>
            !location.IsDeleted &&
            location.IsActive &&
            location.AttendanceVerificationMode == AttendanceMethod.GpsAndQr);

        if (anyQrRequiredLocation && !HasQrReadyWorkLocation(workLocations))
        {
            throw new ArgumentException(
                "برای فعال‌سازی مرکز، هر محل کار فعالی که روش «QR_CODE_AND_GPS» دارد باید کد QR فعال داشته باشد.");
        }
    }

    /// <summary>
    /// Used when a center manager switches a location to QR_CODE_AND_GPS. Kept for compatibility with the
    /// legacy center-level setting.
    /// </summary>
    public static void EnsureQrConfigurationIsReady(IEnumerable<WorkLocation> workLocations)
    {
        bool hasAnyReadyLocation = workLocations.Any(location =>
            !location.IsDeleted &&
            location.IsActive &&
            location.QrCodeEnabled &&
            !string.IsNullOrWhiteSpace(location.QrCodeIdentifier));

        if (!hasAnyReadyLocation)
        {
            throw new ArgumentException(
                "برای فعال‌سازی روش «GPS + QR Code»، ابتدا باید حداقل یک محل کار فعال با کد QR فعال برای این مرکز ثبت شود.");
        }
    }
}
