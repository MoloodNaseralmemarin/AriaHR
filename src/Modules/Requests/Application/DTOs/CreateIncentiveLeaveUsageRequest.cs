using AriaHR.Modules.Requests.Domain.Enums;

namespace AriaHR.Modules.Requests.Application.DTOs;

public class CreateIncentiveLeaveUsageRequest
{
    public Guid EntitlementId { get; set; }
    public IncentiveLeaveUsageType UsageType { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Reason { get; set; }
    public string? IdempotencyKey { get; set; }
}