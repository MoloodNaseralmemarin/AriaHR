using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Application.Services;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public class GetMyAttendanceSummaryUseCase : IGetMyAttendanceSummaryUseCase
{
    private readonly IAttendanceRecordRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;

    public GetMyAttendanceSummaryUseCase(
        IAttendanceRecordRepository repository,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUserService = currentUserService ?? throw new ArgumentNullException(nameof(currentUserService));
        _employeeLookupService = employeeLookupService ?? throw new ArgumentNullException(nameof(employeeLookupService));
    }

    public async Task<IReadOnlyList<DailyAttendanceSummaryDto>> ExecuteAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService.UserId;
        if (userId == Guid.Empty)
        {
            throw new UnauthorizedAccessException("کاربر احراز هویت نشده است.");
        }

        var employeeDetails = await _employeeLookupService.GetEmployeeDetailsByUserIdAsync(userId, cancellationToken);
        if (!employeeDetails.HasValue)
        {
            return Array.Empty<DailyAttendanceSummaryDto>();
        }

        var (employeeId, _) = employeeDetails.Value;

        var records = await _repository.GetByEmployeeIdAsync(employeeId, startDate, endDate, cancellationToken);
        if (records.Count == 0)
        {
            return Array.Empty<DailyAttendanceSummaryDto>();
        }

        var zone = TimezoneHelper.ResolveTimeZone(null);
        var totals = AttendanceDurationCalculator.CalculateDailyTotals(records, zone);

        var summaries = totals
            .OrderBy(pair => pair.Key)
            .Select(pair =>
            {
                var dayRecords = records
                    .Where(r =>
                    {
                        var checkIn = AttendanceDurationCalculator.ResolveCheckInUtc(r);
                        return checkIn.HasValue &&
                               TimezoneHelper.ConvertUtcToLocalDate(checkIn.Value, zone) == pair.Key;
                    })
                    .ToList();

                var incomplete = dayRecords.Count(r => AttendanceDurationCalculator.Calculate(r) is null);

                return new DailyAttendanceSummaryDto(
                    pair.Key,
                    dayRecords.Count,
                    incomplete,
                    pair.Value.TotalSeconds);
            })
            .ToList();

        return summaries;
    }
}
