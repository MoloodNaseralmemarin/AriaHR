using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class GetMyCorrectionRequestsUseCase : IGetMyCorrectionRequestsUseCase
{
    private readonly IAttendanceCorrectionRequestRepository _repo;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmployeeLookupService _employeeLookup;

    public GetMyCorrectionRequestsUseCase(IAttendanceCorrectionRequestRepository repo, ICurrentUserService currentUser, IEmployeeLookupService employeeLookup)
    {
        _repo = repo; _currentUser = currentUser; _employeeLookup = employeeLookup;
    }

    public async Task<IReadOnlyList<AttendanceCorrectionRequestDto>> ExecuteAsync(CancellationToken ct = default)
    {
        var details = await _employeeLookup.GetEmployeeDetailsByUserIdAsync(_currentUser.UserId, ct);
        if (!details.HasValue) throw new UnauthorizedAccessException("Unable to resolve employee.");
        var list = await _repo.GetByEmployeeIdAsync(details.Value.EmployeeId, ct);
        return list.Select(Map).ToList();
    }

    private static AttendanceCorrectionRequestDto Map(Domain.Entities.AttendanceCorrectionRequest e) => new()
    {
        Id = e.Id,
        OrganizationId = e.OrganizationId,
        CenterId = e.CenterId,
        EmployeeId = e.EmployeeId,
        AttendanceRecordId = e.AttendanceRecordId,
        AttendanceDate = e.AttendanceDate,
        ShiftId = e.ShiftId,
        CorrectionType = e.CorrectionType,
        RequestedCheckInTimeUtc = e.RequestedCheckInTimeUtc,
        RequestedCheckOutTimeUtc = e.RequestedCheckOutTimeUtc,
        Reason = e.Reason,
        SubmittedAtUtc = e.SubmittedAtUtc,
        Status = e.Status,
        ReviewerUserId = e.ReviewerUserId,
        ReviewedAtUtc = e.ReviewedAtUtc,
        RejectionReason = e.RejectionReason,
        RequiresEscalation = e.RequiresEscalation
    };
}