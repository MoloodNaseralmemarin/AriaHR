namespace AriaHR.Modules.Attendance.Application.DTOs;

/// <summary>
/// Total attendance duration for one local attendance day, summed across all sessions of that day.
/// </summary>
public sealed record DailyAttendanceSummaryDto(
    DateOnly Date,
    int SessionCount,
    int IncompleteSessionCount,
    double TotalDurationSeconds);
