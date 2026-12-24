using AriaHR.Modules.Scheduling.Application.DTOs;
using AriaHR.Modules.Scheduling.Application.Shifts;
using AriaHR.Modules.Scheduling.Domain.Entities;

namespace AriaHR.Modules.Scheduling.Application.Mappings;

public static class ShiftMappings
{
    public static ShiftDto ToDto(this Shift shift)
    {
        return new ShiftDto(
            shift.Id,
            shift.OrganizationId,
            shift.Name,
            shift.StartTime,
            shift.EndTime,
            shift.IsActive,
            shift.DeactivationReason,
            shift.DeactivatedAtUtc,
            shift.DeactivatedByUserId,
            ShiftTimeRules.GetDurationMinutes(shift.StartTime, shift.EndTime),
            ShiftTimeRules.IsOvernight(shift.StartTime, shift.EndTime),
            shift.CreatedAtUtc);
    }
}
