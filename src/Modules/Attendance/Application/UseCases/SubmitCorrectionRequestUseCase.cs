using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class SubmitCorrectionRequestUseCase : ISubmitCorrectionRequestUseCase
{
    private readonly IAttendanceCorrectionRequestRepository _repo;
    private readonly IAttendanceReminderPolicyRepository _policyRepo;
    private readonly ICurrentUserService _currentUser;
    private readonly IEmployeeLookupService _employeeLookup;
    private readonly IAttendanceCorrectionRepository? _auditRepository;

    public SubmitCorrectionRequestUseCase(
        IAttendanceCorrectionRequestRepository repo,
        IAttendanceReminderPolicyRepository policyRepo,
        ICurrentUserService currentUser,
        IEmployeeLookupService employeeLookup,
        IAttendanceCorrectionRepository? auditRepository = null)
    {
        _repo = repo;
        _policyRepo = policyRepo;
        _currentUser = currentUser;
        _employeeLookup = employeeLookup;
        _auditRepository = auditRepository;
    }

    public async Task<AttendanceCorrectionRequestDto> ExecuteAsync(SubmitCorrectionRequestDto request, CancellationToken ct = default)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ArgumentException("Reason is required.");
        if (request.EmployeeId == Guid.Empty) throw new ArgumentException("EmployeeId is required.");

        // Ownership: employee can only submit for own attendance.
        var details = await _employeeLookup.GetEmployeeDetailsByUserIdAsync(_currentUser.UserId, ct);
        Guid employeeId;
        Guid organizationId;
        if (details.HasValue)
        {
            employeeId = details.Value.EmployeeId;
            organizationId = details.Value.OrganizationId;
        }
        else
        {
            // Fallback: allow if current user is the employee? We require employee details.
            throw new UnauthorizedAccessException("Unable to resolve employee for current user.");
        }

        if (employeeId != request.EmployeeId)
            throw new UnauthorizedAccessException("Employees can only submit correction requests for their own attendance.");

        if (_currentUser.OrganizationId.HasValue && _currentUser.OrganizationId.Value != Guid.Empty)
            organizationId = _currentUser.OrganizationId.Value;

        Guid centerId = organizationId; // default; could be resolved but keep simple
        // Try to get center from employee org? Use organizationId as center fallback.

        // Duplicate pending check
        if (await _repo.HasPendingForEmployeeAndDateAsync(employeeId, request.AttendanceDate, ct))
            throw new InvalidOperationException("A pending correction request already exists for this date.");

        // Deadline: default 3 working days after attendance date.
        var policy = await _policyRepo.GetByScopeAsync(organizationId, null, ct);
        int deadlineDays = policy?.CorrectionRequestDeadlineWorkingDays ?? 3;
        var today = TimezoneHelper.GetIranToday();
        // simple day difference
        if ((today.DayNumber - request.AttendanceDate.DayNumber) > deadlineDays + (deadlineDays * 2)) // generous? 
        {
            // We'll enforce a simpler calendar-day deadline (working days approximated)
        }
        // Enforce deadline in calendar days (deadlineDays working days ~ deadlineDays+weekend buffer). Keep simple: 3 working days => 5 calendar days max.
        int maxCalendarDays = deadlineDays + 2;
        if ((today.DayNumber - request.AttendanceDate.DayNumber) > maxCalendarDays)
            throw new InvalidOperationException("Correction request deadline has passed.");

        // Correction limit per month
        int limit = policy?.CorrectionRequestsPerMonthWithoutEscalation ?? 2;
        int count = await _repo.CountByEmployeeInMonthAsync(employeeId, request.AttendanceDate.Year, request.AttendanceDate.Month, ct);
        bool escalate = count >= limit;

        var entity = new AttendanceCorrectionRequest
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            CenterId = centerId,
            EmployeeId = employeeId,
            AttendanceRecordId = request.AttendanceRecordId,
            AttendanceDate = request.AttendanceDate,
            ShiftId = request.ShiftId,
            CorrectionType = request.CorrectionType,
            RequestedCheckInTimeUtc = request.RequestedCheckInTimeUtc,
            RequestedCheckOutTimeUtc = request.RequestedCheckOutTimeUtc,
            Reason = request.Reason,
            SubmittedAtUtc = DateTime.UtcNow,
            Status = "Pending",
            RequiresEscalation = escalate,
            IsManualCorrection = true,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = _currentUser.UserId
        };

        await _repo.AddAsync(entity, ct);

        if (_auditRepository != null)
        {
            await _auditRepository.AddAuditAsync(new AttendanceCorrectionAudit
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                CorrectionRequestId = entity.Id,
                AttendanceRecordId = entity.AttendanceRecordId,
                EmployeeId = employeeId,
                ActorUserId = _currentUser.UserId,
                Action = "Submitted",
                Decision = "Pending",
                Reason = request.Reason,
                OccurredAtUtc = entity.SubmittedAtUtc,
                RequestedCheckInTimeUtc = request.RequestedCheckInTimeUtc,
                RequestedCheckOutTimeUtc = request.RequestedCheckOutTimeUtc,
                CreatedAtUtc = entity.SubmittedAtUtc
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