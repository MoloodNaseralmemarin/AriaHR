using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Services;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class ReviewCorrectionRequestUseCase : IReviewCorrectionRequestUseCase
{
    private readonly IAttendanceCorrectionRequestRepository _repo;
    private readonly ICurrentUserService _currentUser;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IAttendanceEmployeeDirectory? _employeeDirectory;
    private readonly IAttendanceCorrectionRepository? _auditRepository;
    private readonly IAttendanceReminderPolicyRepository? _policyRepository;

    public ReviewCorrectionRequestUseCase(
        IAttendanceCorrectionRequestRepository repo,
        ICurrentUserService currentUser,
        IAttendanceRecordRepository attendanceRepo,
        IAttendanceEmployeeDirectory? employeeDirectory = null,
        IAttendanceCorrectionRepository? auditRepository = null,
        IAttendanceReminderPolicyRepository? policyRepository = null)
    {
        _repo = repo; _currentUser = currentUser; _attendanceRepo = attendanceRepo;
        _employeeDirectory = employeeDirectory;
        _auditRepository = auditRepository;
        _policyRepository = policyRepository;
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

        // Prevent self-approval.
        if (_employeeDirectory != null)
        {
            var employeeUserId = await _employeeDirectory.GetUserIdForEmployeeAsync(entity.EmployeeId, ct);
            if (employeeUserId.HasValue && employeeUserId.Value == _currentUser.UserId)
            {
                throw new UnauthorizedAccessException("Employees cannot approve their own correction requests.");
            }
        }

        if (entity.Status != "Pending")
            throw new InvalidOperationException("Request is not pending.");

        var decision = review.Decision?.Trim();
        var reviewedAt = DateTime.UtcNow;
        AttendanceRecord? originalRecord = null;
        if (entity.AttendanceRecordId.HasValue)
        {
            originalRecord = await _attendanceRepo.GetByIdAsync(entity.AttendanceRecordId.Value, ct);
        }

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

            // Update effective attendance calculation without destroying original evidence.
            if (originalRecord != null)
            {
                if (entity.RequestedCheckInTimeUtc.HasValue)
                {
                    originalRecord.EffectiveCheckInTimeUtc = entity.RequestedCheckInTimeUtc;
                    originalRecord.CheckInCorrectionRequestId = entity.Id;
                }
                if (entity.RequestedCheckOutTimeUtc.HasValue)
                {
                    originalRecord.EffectiveCheckOutTimeUtc = entity.RequestedCheckOutTimeUtc;
                    originalRecord.CheckOutCorrectionRequestId = entity.Id;
                }
                originalRecord.ManualCorrectionApplied = true;
                originalRecord.RecordSource = string.IsNullOrWhiteSpace(originalRecord.RecordSource)
                    ? "ManualCorrection"
                    : originalRecord.RecordSource;
                await _attendanceRepo.UpdateAsync(originalRecord, ct);
            }
        }
        else
        {
            throw new ArgumentException("Invalid decision.");
        }

        entity.ReviewerUserId = _currentUser.UserId;
        entity.ReviewedAtUtc = reviewedAt;
        entity.ReviewerNotes = review.ReviewerNotes ?? entity.ReviewerNotes;
        entity.UpdatedAtUtc = DateTime.UtcNow;
        entity.UpdatedByUserId = _currentUser.UserId;

        await _repo.UpdateAsync(entity, ct);

        if (_auditRepository != null)
        {
            await _auditRepository.AddAuditAsync(new AttendanceCorrectionAudit
            {
                Id = Guid.NewGuid(),
                OrganizationId = entity.OrganizationId,
                CorrectionRequestId = entity.Id,
                AttendanceRecordId = entity.AttendanceRecordId,
                EmployeeId = entity.EmployeeId,
                ActorUserId = _currentUser.UserId,
                Action = "Review",
                Decision = decision,
                Reason = string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase)
                    ? review.RejectionReason
                    : review.ReviewerNotes ?? entity.Reason,
                OccurredAtUtc = reviewedAt,
                OriginalCheckInTimeUtc = originalRecord?.CheckInTime,
                OriginalCheckOutTimeUtc = originalRecord?.CheckOutTime,
                OriginalMethod = originalRecord?.Method,
                OriginalDeviceInfo = originalRecord?.DeviceInfo,
                RequestedCheckInTimeUtc = entity.RequestedCheckInTimeUtc,
                RequestedCheckOutTimeUtc = entity.RequestedCheckOutTimeUtc,
                EffectiveCheckInTimeUtc = originalRecord?.EffectiveCheckInTimeUtc,
                EffectiveCheckOutTimeUtc = originalRecord?.EffectiveCheckOutTimeUtc,
                CreatedAtUtc = reviewedAt
            }, ct);
            await _auditRepository.SaveChangesAsync(ct);
        }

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