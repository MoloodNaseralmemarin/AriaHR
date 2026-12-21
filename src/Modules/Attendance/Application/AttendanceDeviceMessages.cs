namespace AriaHR.Modules.Attendance.Application;

/// <summary>
/// Stable user-facing messages for device binding and attendance device validation.
/// </summary>
public static class AttendanceDeviceMessages
{
    public const string DeviceRequired = "اطلاعات دستگاه (شناسه دستگاه، چالش و امضا) ناقص است.";

    public const string AlreadyBound =
        "این حساب کاربری به دستگاه دیگری متصل است. برای ثبت تردد، لطفاً از دستگاه ثبت‌شده خود استفاده کنید.";

    public const string CheckoutDifferentDevice =
        "برای ثبت خروج، باید از همان دستگاهی استفاده کنید که ورود خود را با آن ثبت کرده‌اید.";
}
