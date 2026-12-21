using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;

namespace AriaHR.Modules.Attendance.Application.Repositories;

public interface IAttendanceCorrectionRepository
{
    Task AddRequestAsync(AttendanceCorrectionRequest request, CancellationToken cancellationToken = default);
    Task<AttendanceCorrectionRequest?> GetRequestByIdAsync(Guid id, bool tracking = false, CancellationToken cancellationToken = default);
    Task<bool> HasActiveConflictingRequestAsync(
        Guid employeeId,
        DateOnly attendanceDate,
        CorrectionType correctionType,
        CancellationToken cancellationToken = default);
    Task<int> CountEmployeeRequestsForMonthAsync(
        Guid employeeId,
        int year,
        int month,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceCorrectionRequest>> GetEmployeeRequestsAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AttendanceCorrectionRequest> Items, int TotalCount)> GetRequestsForScopeAsync(
        Guid? organizationId,
        CorrectionRequestStatus? status,
        Guid? employeeId,
        DateOnly? startDate,
        DateOnly? endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task AddAuditAsync(AttendanceCorrectionAudit audit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceCorrectionAudit>> GetAuditsForRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
