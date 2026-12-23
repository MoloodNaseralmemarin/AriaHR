using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Utils;

namespace AriaHR.Modules.Attendance.Application.Services;

/// <summary>
/// Single source of truth for attendance duration calculations.
/// Durations are kept as <see cref="TimeSpan"/> so sub-minute intervals are never truncated to minutes.
/// Effective (corrected) timestamps take precedence over the original evidence timestamps.
/// </summary>
public static class AttendanceDurationCalculator
{
    /// <summary>
    /// Returns the effective check-in timestamp in UTC, or null when no check-in exists.
    /// </summary>
    public static DateTime? ResolveCheckInUtc(AttendanceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var checkIn = record.EffectiveCheckInTimeUtc ?? record.CheckInTime;
        return checkIn == default ? null : checkIn;
    }

    /// <summary>
    /// Returns the effective check-out timestamp in UTC, or null when the record is incomplete.
    /// </summary>
    public static DateTime? ResolveCheckOutUtc(AttendanceRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return record.EffectiveCheckOutTimeUtc ?? record.CheckOutTime;
    }

    /// <summary>
    /// Calculates the duration of one attendance session.
    /// Returns null when the session is incomplete (missing check-in or check-out).
    /// A reversed interval is never reported as a negative duration; it returns zero.
    /// </summary>
    public static TimeSpan? Calculate(AttendanceRecord record)
    {
        var checkIn = ResolveCheckInUtc(record);
        var checkOut = ResolveCheckOutUtc(record);

        if (checkIn is null || checkOut is null)
        {
            return null;
        }

        var duration = checkOut.Value - checkIn.Value;
        return duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
    }

    /// <summary>
    /// Sums the actual intervals of all completed sessions. Incomplete sessions contribute nothing.
    /// </summary>
    public static TimeSpan CalculateTotal(IEnumerable<AttendanceRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        var total = TimeSpan.Zero;
        foreach (var record in records)
        {
            var duration = Calculate(record);
            if (duration.HasValue)
            {
                total += duration.Value;
            }
        }

        return total;
    }

    /// <summary>
    /// Groups records by Iran local attendance date (based on the effective check-in) and sums
    /// the actual intervals of every completed session in that day.
    /// </summary>
    public static IReadOnlyDictionary<DateOnly, TimeSpan> CalculateDailyTotals(
        IEnumerable<AttendanceRecord> records,
        TimeZoneInfo? timeZone = null)
    {
        ArgumentNullException.ThrowIfNull(records);

        var zone = timeZone ?? TimezoneHelper.ResolveTimeZone(null);
        var totals = new Dictionary<DateOnly, TimeSpan>();

        foreach (var record in records)
        {
            var checkIn = ResolveCheckInUtc(record);
            if (checkIn is null)
            {
                continue;
            }

            var localDate = TimezoneHelper.ConvertUtcToLocalDate(checkIn.Value, zone);
            var duration = Calculate(record) ?? TimeSpan.Zero;
            totals[localDate] = totals.TryGetValue(localDate, out var current)
                ? current + duration
                : duration;
        }

        return totals;
    }
}
