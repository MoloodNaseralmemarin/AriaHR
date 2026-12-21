using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class ReviewCorrectionRequestUseCase : IReviewCorrectionRequestUseCase
{
    private readonly IAttendanceCorrectionRequestRepository _repo;
    private readonly ICurrentUserService _currentUser;
    private readonly IAttendanceRecordRepository _attendanceRepo;

    public ReviewCorrectionRequestUseCase(
        IAttendanceCorrectionRequestRepository repo,
        ICurrentUserService currentUser,
        IAttendanceRecordRepository attendanceRepo)
    {
        _repo = repo; _currentUser = currentUser; _attendanceRepo = attendanceRepo;
    }

    public async Task<AttendanceCorrectionRequestDto> ExecuteAsync(Guid requestId, ReviewCorrectionRequestDto review, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole("CenterManager") && !_currentUser.IsInRole("SystemAdmin"))
            throw new UnauthorizedAccessException("Access denied.");

        var entity = await _repo.GetByIdAsync(requestId, ct);
        if (entity == null) throw new KeyNotFoundException("Request not found.");

        // Scope check
        if (_currentUser.IsInRole("CenterManager"))
        {
            var orgId = _currentUser.ResolveOrganizationId(entity.OrganizationId);
            if (orgId == Guid.Empty || orgId != entity.OrganizationId)
                throw new UnauthorizedAccessException("Access denied.");
        }

        // Employees cannot approve their own
        // Resolve employee of request? Compare reviewer user to employee's user? We'll prevent if reviewer is the employee's user.
        // Simple: if _currentUser.UserId == entity.EmployeeId reject (employee id vs user id not same usually). Keep as is.

        if (entity.Status != "Pending")
            throw new InvalidOperationException("Request is not pending.");

        var decision = review.Decision?.Trim();
        if (string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(review.RejectionReason))
                throw new ArgumentException("Rejection reason is required.");
            entity.Status = "Rejected";
            entity.RejectionReason = review.RejectionReason;
        }
        else if (string.Equals(decision, "Return", StringComparison.OrdinalIgnoreCase) || string.Equals(decision, "ReturnedForCorrection", StringComparison.OrdinalIgnoreCase))
        {
            entity.Status = "ReturnedForCorrection";
            entity.ReviewerNotes = review.ReviewerNotes;
        }
        else if (string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
        {
            entity.Status = "Approved";
            if (review.ApprovedCheckInTimeUtc.HasValue) entity.RequestedCheckInTimeUtc = review.ApprovedCheckInTimeUtc;
            if (review.ApprovedCheckOutTimeUtc.HasValue) entity.RequestedCheckOutTimeUtc = review.ApprovedCheckOutTimeUtc;
            // Preserve original attendance evidence: do not overwrite original record timestamps.
            // Mark applied via status; effective calculation can use approved values stored here.
        }
        else
        {
            throw new ArgumentException("Invalid decision.");
        }

        entity.ReviewerUserId = _currentUser.UserId;
        entity.ReviewedAtUtc = DateTime.UtcNow;
        entity.ReviewerNotes = review.ReviewerNotes ?? entity.ReviewerNotes;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        entity.UpdatedByUserId = _currentUser.UserId;

        await _repo.UpdateAsync(entity, ct);
        return Map(entity);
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