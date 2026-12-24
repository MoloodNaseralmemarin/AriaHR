namespace AriaHR.Modules.Scheduling.Application.DTOs;

public record ShiftDto(
    Guid Id,
    Guid OrganizationId,
    string Name,
    TimeOnly StartTime,
    TimeOnly EndTime,
    bool IsActive,
    string? DeactivationReason = null,
    DateTime? DeactivatedAtUtc = null,
    Guid? DeactivatedByUserId = null,
    int DurationMinutes = 0,
    bool IsOvernight = false,
    DateTime CreatedAtUtc = default);
