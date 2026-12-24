using AriaHR.Modules.Requests.Domain.Enums;
using AriaHR.Shared;

namespace AriaHR.Modules.Requests.Domain.Entities;

/// <summary>
/// Incentive leave entitlement assigned by a Center Manager to an employee.
/// </summary>
public class IncentiveLeaveEntitlement : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }

    public IncentiveLeavePeriod Period { get; set; }
    public IncentiveLeaveUnit Unit { get; set; }
    public decimal AllocatedAmount { get; set; }

    public DateOnly EffectiveStartDate { get; set; }
    public DateOnly? ExpirationDate { get; set; }

    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public bool AutoApproveLateArrival { get; set; } = true;
    public bool AutoApproveEarlyDeparture { get; set; } = true;

    public string? DeactivationReason { get; set; }
    public DateTime? DeactivatedAtUtc { get; set; }
    public Guid? DeactivatedByUserId { get; set; }

    public ICollection<IncentiveLeaveUsage> Usages { get; set; } = new List<IncentiveLeaveUsage>();
}