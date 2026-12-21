namespace AriaHR.Modules.Attendance.Domain.Enums;

public enum AttendanceNotificationEventType
{
    LateArrival = 1,
    MissingCheckIn = 2,
    MissingCheckOut = 3,
    AttendanceReminder = 4,
    CorrectionRequest = 5,
    CorrectionRequestApproved = 6,
    CorrectionRequestRejected = 7,
    CorrectionRequestReturned = 8
}