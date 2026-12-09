using AriaHR.Modules.Organization.Application.Options;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Shared.Enums;

namespace AriaHR.Modules.Organization.Application.Validators;

public static class WorkLocationInputValidator
{
    public const int MaxNameLength = 200;

    public static string ValidateName(string? name)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("نام محل کار الزامی است.");
        }

        if (normalized.Length > MaxNameLength)
        {
            throw new ArgumentException($"نام محل کار نمی‌تواند بیشتر از {MaxNameLength} کاراکتر باشد.");
        }

        return normalized;
    }

    public static void ValidateCoordinates(decimal latitude, decimal longitude)
    {
        if (latitude < -90m || latitude > 90m)
        {
            throw new ArgumentException("عرض جغرافیایی باید بین ۹۰- و ۹۰ باشد.");
        }

        if (longitude < -180m || longitude > 180m)
        {
            throw new ArgumentException("طول جغرافیایی باید بین ۱۸۰- و ۱۸۰ باشد.");
        }
    }

    public static void ValidateRadius(decimal allowedRadiusInMeters, QrCodeOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (allowedRadiusInMeters < options.MinAllowedRadiusMeters)
        {
            throw new ArgumentException($"شعاع محدوده باید حداقل {options.MinAllowedRadiusMeters} متر باشد.");
        }

        if (allowedRadiusInMeters > options.MaxAllowedRadiusMeters)
        {
            throw new ArgumentException($"شعاع محدوده نمی‌تواند بیشتر از {options.MaxAllowedRadiusMeters} متر باشد.");
        }
    }

    /// <summary>
    /// Resolves the requested attendance verification mode. Null means "not supplied": the caller decides
    /// whether that means the default mode (create) or keeping the stored value (update).
    /// Unsupported values are rejected so a typo can never silently disable QR validation.
    /// </summary>
    public static AttendanceMethod? ParseVerificationMode(string? requestedMode)
    {
        if (string.IsNullOrWhiteSpace(requestedMode))
        {
            return null;
        }

        if (!AttendanceVerificationModes.TryParse(requestedMode, out var mode) ||
            !AttendanceVerificationModes.IsSupported(mode))
        {
            throw new ArgumentException(
                $"روش احراز هویت حضور نامعتبر است. مقادیر مجاز: {AttendanceVerificationModes.GpsOnlyName} یا {AttendanceVerificationModes.QrCodeAndGpsName}.");
        }

        return mode;
    }

    /// <summary>
    /// QR scanning is only possible in QR_CODE_AND_GPS mode, so the flag always follows the mode instead of
    /// being an independent switch that could contradict it.
    /// </summary>
    public static bool ResolveQrCodeEnabled(AttendanceMethod mode)
    {
        return mode == AttendanceMethod.GpsAndQr;
    }

    /// <summary>
    /// Parses the QR mode name sent by the client. An empty value keeps the fallback; an unknown value is
    /// rejected so a typo cannot silently change how attendance is verified.
    /// </summary>
    public static QrCodeMode ParseQrCodeMode(string? requestedMode, QrCodeMode fallback = QrCodeMode.Static)
    {
        if (string.IsNullOrWhiteSpace(requestedMode))
        {
            return fallback;
        }

        if (!Enum.TryParse<QrCodeMode>(requestedMode.Trim(), ignoreCase: true, out var mode) ||
            !Enum.IsDefined(typeof(QrCodeMode), mode))
        {
            throw new ArgumentException("حالت کد کیوآر معتبر نمی‌باشد.");
        }

        return mode;
    }

    public static int ValidateRotationInterval(int? requestedMinutes, QrCodeOptions options)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        int min = options.MinRotationIntervalMinutes > 0 ? options.MinRotationIntervalMinutes : 1;
        int max = options.MaxRotationIntervalMinutes >= min ? options.MaxRotationIntervalMinutes : min;

        if (!requestedMinutes.HasValue)
        {
            return options.ClampRotationInterval(null);
        }

        if (requestedMinutes.Value < min || requestedMinutes.Value > max)
        {
            throw new ArgumentException($"بازه چرخش کد کیوآر باید بین {min} و {max} دقیقه باشد.");
        }

        return requestedMinutes.Value;
    }
}
