namespace AriaHR.Modules.Attendance.Application.Options;

public class AttendanceReminderOptions
{
    public const string SectionName = "Attendance:Reminders";

    public bool BackgroundProcessingEnabled { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 60;
    public int BatchSize { get; set; } = 100;
    public int MaxAttempts { get; set; } = 3;
    public int ScheduleLookbackDays { get; set; } = 1;
    public int DetectionLookbackDays { get; set; } = 2;
    public int DetectionIntervalMinutes { get; set; } = 5;
}
