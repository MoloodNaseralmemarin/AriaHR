using AriaHR.Modules.Attendance.Application.DTOs;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetIncompleteAttendanceUseCase
{
    Task<IReadOnlyList<AttendanceRecordDto>> ExecuteAsync(
        Guid? organizationId = null,
        DateOnly? date = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        Guid? employeeId = null,
        CancellationToken cancellationToken = default);
}

public interface IGetIncompleteAttendanceReportUseCase : IGetIncompleteAttendanceUseCase
{
}