using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Domain.Enums;
using AriaHR.Shared.Contracts.Attendance;
using AriaHR.Shared.Utils;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Attendance.Application.Services;

/// <summary>
/// Detects incomplete attendance records and scheduled days without any attendance.
/// Idempotent: repeated runs reuse dedupe keys and never invent attendance timestamps.
/// </summary>
public sealed class IncompleteAttendanceDetectionService
{
    private readonly IAttendanceRecordRepository _attendanceRepository;
    private readonly IAttendanceIncompleteRepository _incompleteRepository;
    private readonly IAttendanceScheduleLookupService _scheduleLookup;
    private readonly ILogger<IncompleteAttendanceDetectionService>? _logger;

    public IncompleteAttendanceDetectionService(
        IAttendanceRecordRepository attendanceRepository,
        IAttendanceIncompleteRepository incompleteRepository,
        IAttendanceScheduleLookupService scheduleLookup,
        ILogger<IncompleteAttendanceDetectionService>? logger = null)
    {
        _attendanceRepository = attendanceRepository ?? throw new ArgumentNullException(nameof(attendanceRepository));
        _incompleteRepository = incompleteRepository ?? throw new ArgumentNullException(nameof(incompleteRepository));
        _scheduleLookup = scheduleLookup ?? throw new ArgumentNullException(nameof(scheduleLookup));
        _logger = logger;
    }

    public async Task<int> DetectAsync(
        Guid? organizationId,
        DateOnly startLocalDate,
        DateOnly endLocalDate,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var zone = TimezoneHelper.ResolveTimeZone(null);
        var startUtc = TimezoneHelper.ConvertLocalToUtc(startLocalDate, TimeOnly.MinValue, zone);
        var endUtc = TimezoneHelper.ConvertLocalToUtc(endLocalDate.AddDays(1), TimeOnly.MinValue, zone);
        var utcNow = nowUtc.Kind == DateTimeKind.Utc ? nowUtc : DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);

        var records = await _attendanceRepository.GetForDetectionAsync(organizationId, startUtc, endUtc, cancellationToken);
        int created = 0;

        foreach (var record in records)
        {
            var checkIn = record.EffectiveCheckInTimeUtc ?? record.CheckInTime;
            var checkOut = record.EffectiveCheckOutTimeUtc ?? record.CheckOutTime;

            IncompleteAttendanceReason? reason = null;

            if (checkIn == default && checkOut.HasValue)
            {
                reason = IncompleteAttendanceReason.MissingCheckIn;
            }
            else if (checkOut.HasValue && checkIn != default && checkOut.Value < checkIn)
            {
                reason = IncompleteAttendanceReason.InvalidSequence;
            }
            else if (!checkOut.HasValue)
            {
                reason = IncompleteAttendanceReason.MissingCheckOut;
            }

            if (reason.HasValue)
            {
                record.IsIncomplete = true;
                record.IncompleteReason = reason.Value.ToString();

                var localDate = TimezoneHelper.ConvertUtcToLocalDate(checkIn != default ? checkIn : record.CreatedAtUtc, zone);
                var dedupeKey = $"record:{record.Id:N}:{reason.Value}";
                if (!await _incompleteRepository.FlagExistsAsync(dedupeKey, cancellationToken))
                {
                    await _incompleteRepository.AddFlagAsync(new AttendanceIncompleteFlag
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = record.OrganizationId,
                        EmployeeId = record.EmployeeId,
                        AttendanceDate = localDate,
                        AttendanceRecordId = record.Id,
                        Reason = reason.Value,
                        Status = "Open",
                        DetectedAtUtc = utcNow,
                        DedupeKey = dedupeKey,
                        CreatedAtUtc = utcNow
                    }, cancellationToken);
                    created++;
                }
            }
            else if (record.IsIncomplete)
            {
                record.IsIncomplete = false;
                record.IncompleteReason = null;
            }
        }

        // Detect scheduled working days where both events are missing.
        for (var date = startLocalDate; date <= endLocalDate; date = date.AddDays(1))
        {
            var assignments = await _scheduleLookup.GetAssignmentsForDateAsync(organizationId, date, cancellationToken);
            foreach (var assignment in assignments)
            {
                if (!assignment.IsShiftActive)
                {
                    continue;
                }

                if (await _scheduleLookup.IsHolidayAsync(assignment.OrganizationId, date, cancellationToken))
                {
                    continue;
                }

                var employeeRecords = await _attendanceRepository.GetByEmployeeBetweenUtcAsync(
                    assignment.EmployeeId,
                    TimezoneHelper.ConvertLocalToUtc(date, TimeOnly.MinValue, zone),
                    TimezoneHelper.ConvertLocalToUtc(date.AddDays(1), TimeOnly.MinValue, zone),
                    cancellationToken);

                if (employeeRecords.Any(r =>
                        (r.EffectiveCheckInTimeUtc ?? r.CheckInTime) != default ||
                        (r.EffectiveCheckOutTimeUtc ?? r.CheckOutTime).HasValue))
                {
                    continue;
                }

                var dedupeKey = $"schedule:{assignment.EmployeeId:N}:{date:yyyyMMdd}:{assignment.ShiftId:N}:{IncompleteAttendanceReason.MissingBoth}";
                if (!await _incompleteRepository.FlagExistsAsync(dedupeKey, cancellationToken))
                {
                    await _incompleteRepository.AddFlagAsync(new AttendanceIncompleteFlag
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = assignment.OrganizationId,
                        EmployeeId = assignment.EmployeeId,
                        AttendanceDate = date,
                        ShiftId = assignment.ShiftId,
                        Reason = IncompleteAttendanceReason.MissingBoth,
                        Status = "Open",
                        DetectedAtUtc = utcNow,
                        DedupeKey = dedupeKey,
                        CreatedAtUtc = utcNow
                    }, cancellationToken);
                    created++;
                }
            }
        }

        await _incompleteRepository.SaveChangesAsync(cancellationToken);
        await _attendanceRepository.SaveChangesAsync(cancellationToken);

        _logger?.LogInformation("Incomplete attendance detection completed. NewFlags={NewFlags}.", created);
        return created;
    }
}
