using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.Helpers;

/// <summary>
/// Center-level attendance authentication rules. Shared by center creation, the attendance-method update and
/// center activation so the same rule is never implemented twice with different wording.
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
    /// A center that authenticates attendance with GPS + QR needs at least one active work location that can
    /// produce a valid QR code, otherwise its employees could never register attendance.
    /// </summary>
    public static bool HasQrReadyWorkLocation(IEnumerable<WorkLocation> workLocations)
    {
        return workLocations.Any(location =>
            !location.IsDeleted &&
            location.IsActive &&
            location.QrCodeEnabled &&
            !string.IsNullOrWhiteSpace(location.QrCodeIdentifier));
    }

    public static void EnsureQrConfigurationIsReady(IEnumerable<WorkLocation> workLocations)
    {
        if (!HasQrReadyWorkLocation(workLocations))
        {
            throw new ArgumentException(
                "برای فعال‌سازی روش «GPS + QR Code»، ابتدا باید حداقل یک محل کار فعال با کد QR فعال برای این مرکز ثبت شود.");
        }
    }
}
