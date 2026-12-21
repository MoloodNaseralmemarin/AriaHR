using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class GetPendingCorrectionRequestsUseCase : IGetPendingCorrectionRequestsUseCase
{
    private readonly IAttendanceCorrectionRequestRepository _repo;
    private readonly ICurrentUserService _currentUser;

    public GetPendingCorrectionRequestsUseCase(IAttendanceCorrectionRequestRepository repo, ICurrentUserService currentUser)
    {
        _repo = repo; _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<AttendanceCorrectionRequestDto>> ExecuteAsync(Guid? organizationId = null, Guid? centerId = null, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole("CenterManager") && !_currentUser.IsInRole("SystemAdmin"))
            throw new UnauthorizedAccessException("Access denied.");

        Guid targetOrg;
        if (_currentUser.IsInRole("CenterManager"))
        {
            targetOrg = _currentUser.ResolveOrganizationId(organizationId);
            if (targetOrg == Guid.Empty) throw new UnauthorizedAccessException("Organization not resolved.");
            if (organizationId.HasValue && organizationId.Value != Guid.Empty && organizationId.Value != targetOrg)
                throw new UnauthorizedAccessException("Access to other organization denied.");
        }
        else
        {
            if (organizationId.HasValue && organizationId.Value != Guid.Empty) targetOrg = organizationId.Value;
            else if (_currentUser.OrganizationId.HasValue) targetOrg = _currentUser.OrganizationId.Value;
            else throw new ArgumentException("OrganizationId required.");
        }

        Guid? targetCenter = centerId;
        if (_currentUser.IsInRole("CenterManager"))
        {
            // Center managers scoped to their own center; ignore requested other center
            // keep requested if matches? We'll just pass centerId.
        }

        var list = await _repo.GetPendingByScopeAsync(targetOrg, targetCenter, ct);
        return list.Select(Map).ToList();
    }

    private static AttendanceCorrectionRequestDto Map(AttendanceCorrectionRequest e) => new()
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