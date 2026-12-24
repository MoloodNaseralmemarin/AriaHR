using AriaHR.Modules.Requests.Domain.Enums;
using AriaHR.Shared;

namespace AriaHR.Modules.Requests.Domain.Entities;

/// <summary>
/// Records consumption of an incentive leave entitlement.
/// </summary>
public class IncentiveLeaveUsage : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid EntitlementId { get; set; }

    public IncentiveLeaveUsageType UsageType { get; set; }
    public decimal Amount { get; set; }

    public DateOnly Date { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }

    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    public string? Reason { get; set; }
    public string? RejectedReason { get; set; }

    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }

    public string? IdempotencyKey { get; set; }
}