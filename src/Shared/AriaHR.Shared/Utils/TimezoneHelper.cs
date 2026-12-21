namespace AriaHR.Shared.Utils;

public static class TimezoneHelper
{
    public const string IranTimeZoneId = "Asia/Tehran";

    private static readonly TimeZoneInfo IranTimeZone = GetIranTimeZone();

    private static TimeZoneInfo GetIranTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("Iran Standard Time Fallback", TimeSpan.FromHours(3.5), "Iran Standard Time", "Iran Standard Time");
            }
        }
    }

    public static DateTime ConvertUtcToIranTime(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utc, IranTimeZone);
    }

    public static (DateOnly LocalDate, TimeOnly LocalTime) GetIranLocalComponents(DateTime utcDateTime)
    {
        var localDateTime = ConvertUtcToIranTime(utcDateTime);
        return (DateOnly.FromDateTime(localDateTime), TimeOnly.FromDateTime(localDateTime));
    }

    public static DateOnly GetIranToday(DateTime? referenceUtc = null)
    {
        var utc = referenceUtc ?? DateTime.UtcNow;
        return GetIranLocalComponents(utc).LocalDate;
    }

    /// <summary>
    /// Converts the start of an Iran local calendar day (00:00 Iran time) to UTC.
    /// </summary>
    public static DateTime ConvertIranLocalDateToUtcStart(DateOnly iranLocalDate)
    {
        var localDateTime = iranLocalDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(localDateTime, IranTimeZone);
    }

    /// <summary>
    /// Converts the exclusive end of an Iran local calendar day (next day 00:00 Iran time) to UTC.
    /// </summary>
    public static DateTime ConvertIranLocalDateToUtcEndExclusive(DateOnly iranLocalDate)
    {
        return ConvertIranLocalDateToUtcStart(iranLocalDate.AddDays(1));
    }

    public static (DateTime StartUtc, DateTime EndUtc) GetIranLocalDateUtcRange(DateOnly iranLocalDate)
    {
        return (ConvertIranLocalDateToUtcStart(iranLocalDate), ConvertIranLocalDateToUtcEndExclusive(iranLocalDate));
    }

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId) ||
            string.Equals(timeZoneId, IranTimeZoneId, StringComparison.OrdinalIgnoreCase))
        {
            return IranTimeZone;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return IranTimeZone;
        }
        catch (InvalidTimeZoneException)
        {
            return IranTimeZone;
        }
    }

    /// <summary>
    /// Converts a local date and time in the given time zone to UTC.
    /// Invalid daylight-saving local times are moved forward to a valid time.
    /// </summary>
    public static DateTime ConvertLocalToUtc(DateOnly localDate, TimeOnly localTime, TimeZoneInfo timeZone)
    {
        var local = localDate.ToDateTime(localTime, DateTimeKind.Unspecified);

        if (timeZone.IsInvalidTime(local))
        {
            var adjustment = timeZone.GetAdjustmentRules()
                .Where(rule => local.Date >= rule.DateStart && local.Date <= rule.DateEnd)
                .Select(rule => rule.DaylightDelta)
                .FirstOrDefault();
            local = local.Add(adjustment == TimeSpan.Zero ? TimeSpan.FromHours(1) : adjustment);
        }

        return TimeZoneInfo.ConvertTimeToUtc(local, timeZone);
    }

    public static DateOnly ConvertUtcToLocalDate(DateTime utcDateTime, TimeZoneInfo timeZone)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone));
    }

    public static DateTime ConvertUtcToLocalDateTime(DateTime utcDateTime, TimeZoneInfo timeZone)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone);
    }
}
