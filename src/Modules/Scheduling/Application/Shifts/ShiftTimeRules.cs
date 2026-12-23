namespace AriaHR.Modules.Scheduling.Application.Shifts;

/// <summary>
/// Shared validation and duration rules for shift definitions.
/// Overnight shifts are supported: an end time earlier than the start time is treated as the next day.
/// </summary>
public static class ShiftTimeRules
{
    public const int MaxShiftNameLength = 200;

    private const int MinutesPerDay = 24 * 60;

    public static void ValidateNameAndTimes(string? name, TimeOnly startTime, TimeOnly endTime)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("نام شیفت الزامی است.");
        }

        if (name.Trim().Length > MaxShiftNameLength)
        {
            throw new ArgumentException($"نام شیفت نباید بیشتر از {MaxShiftNameLength} کاراکتر باشد.");
        }

        if (startTime == endTime)
        {
            throw new ArgumentException("زمان شروع و پایان شیفت نمی‌توانند یکسان باشند.");
        }
    }

    public static int GetDurationMinutes(TimeOnly startTime, TimeOnly endTime)
    {
        int startMinutes = startTime.Hour * 60 + startTime.Minute;
        int endMinutes = endTime.Hour * 60 + endTime.Minute;

        if (endMinutes < startMinutes)
        {
            endMinutes += MinutesPerDay;
        }

        return Math.Max(0, endMinutes - startMinutes);
    }

    public static bool IsOvernight(TimeOnly startTime, TimeOnly endTime) => endTime < startTime;
}
