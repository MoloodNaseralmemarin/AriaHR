using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.DTOs;

public class UpdateIncentiveLeaveEntitlementRequest
{
    public IncentiveLeavePeriod? Period { get; set; }
    public IncentiveLeaveUnit? Unit { get; set; }
    public decimal? AllocatedAmount { get; set; }
    public DateOnly? EffectiveStartDate { get; set; }
    public DateOnly? ExpirationDate { get; set; }
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
    public bool? AutoApproveLateArrival { get; set; }
    public bool? AutoApproveEarlyDeparture { get; set; }
}