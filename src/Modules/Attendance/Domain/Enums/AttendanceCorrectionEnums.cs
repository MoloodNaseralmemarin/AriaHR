namespace AriaHR.Modules.Attendance.Domain.Enums;

public enum CorrectionType
{
    MissingCheckIn = 1,
    MissingCheckOut = 2,
    MissingBoth = 3,
    IncorrectTimestamp = 4
}

public enum CorrectionRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    ReturnedForCorrection = 4,
    Cancelled = 5
}

public enum ReminderStage
{
    CheckInFirst = 1,
    CheckInSecond = 2,
    CheckOutFirst = 3,
    CheckOutSecond = 4
}

public enum ReminderStatus
{
    Pending = 1,
    Sent = 2,
    Cancelled = 3,
    Failed = 4,
    Processing = 5
}

public enum IncompleteAttendanceReason
{
    MissingCheckOut = 1,
    MissingCheckIn = 2,
    MissingBoth = 3,
    InvalidSequence = 4,
    MultipleSessionsIncomplete = 5
}
