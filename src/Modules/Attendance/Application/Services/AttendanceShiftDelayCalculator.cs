namespace AriaHR.Modules.Attendance.Application.Services;

/// <summary>
/// Pure shift-based late-arrival calculation. Does not use a global schedule.
/// </summary>
public static class AttendanceShiftDelayCalculator
{
    public sealed record Result(
        bool IsMissingCheckIn,
        bool IsOnTime,
        bool IsWithinGrace,
        bool IsLate,
        int ActualDelayMinutes,
        int DelayMinutes);

    public static Result Calculate(DateTime shiftStartLocal, DateTime? actualCheckInLocal, int gracePeriodMinutes)
    {
        if (actualCheckInLocal is null)
        {
            return new Result(true, false, false, false, 0, 0);
        }

        var actualDelay = (int)Math.Floor((actualCheckInLocal.Value - shiftStartLocal).TotalMinutes);
        if (actualDelay <= 0)
        {
            return new Result(false, true, false, false, 0, 0);
        }

        if (actualDelay <= gracePeriodMinutes)
        {
            return new Result(false, false, true, false, actualDelay, 0);
        }

        var lateMinutes = actualDelay - gracePeriodMinutes;
        return new Result(false, false, false, true, actualDelay, lateMinutes);
    }
}