using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.DTOs;

public class IncentiveLeaveBalanceDto
{
    public Guid EntitlementId { get; set; }
    public Guid EmployeeId { get; set; }
    public IncentiveLeavePeriod Period { get; set; }
    public IncentiveLeaveUnit Unit { get; set; }
    public decimal AllocatedAmount { get; set; }
    public decimal UsedAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public DateOnly EffectiveStartDate { get; set; }
    public DateOnly? ExpirationDate { get; set; }
    public bool IsActive { get; set; }
}