using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.DTOs;

public class IncentiveLeaveUsageDto
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid EntitlementId { get; set; }
    public IncentiveLeaveUsageType UsageType { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public RequestStatus Status { get; set; }
    public string? Reason { get; set; }
    public string? RejectedReason { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}