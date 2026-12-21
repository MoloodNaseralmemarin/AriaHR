namespace AriaHR.Modules.Attendance.Application.Services;

public static class SmsTemplates
{
    public const string LateArrival = "کارمند گرامی، ورود شما به شیفت کاری با تأخیر ثبت شده است. میزان تأخیر: {DelayMinutes} دقیقه.";
    public const string MissingCheckIn = "کارمند گرامی، ورود شما برای شیفت کاری امروز هنوز ثبت نشده است. لطفاً وضعیت حضور خود را بررسی کنید.";
    public const string MissingCheckOut = "کارمند گرامی، خروج شما برای شیفت کاری امروز هنوز ثبت نشده است. لطفاً خروج خود را ثبت کنید.";
    public const string CorrectionRequest = "درخواست اصلاح تردد شما با وضعیت {Status} بررسی شد. لطفاً پنل AriaHR را بررسی کنید.";
    public const string CorrectionRequestApproved = "درخواست اصلاح تردد شما تایید شد.";
    public const string CorrectionRequestRejected = "درخواست اصلاح تردد شما رد شد.";
    public const string CorrectionRequestReturned = "درخواست اصلاح تردد شما برای تکمیل اطلاعات ارجاع شد.";
}