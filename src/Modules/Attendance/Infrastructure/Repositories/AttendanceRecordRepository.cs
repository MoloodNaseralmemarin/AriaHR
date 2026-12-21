using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Repositories;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Shared.Utils;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Attendance.Infrastructure.Repositories;

public class AttendanceRecordRepository : IAttendanceRecordRepository
{
    private readonly AttendanceDbContext _dbContext;

    public AttendanceRecordRepository(AttendanceDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<AttendanceRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.AttendanceRecords
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.Id == id, cancellationToken);
    }

    public async Task<AttendanceRecord?> GetActiveCheckInByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.AttendanceRecords
            .FirstOrDefaultAsync(r => !r.IsDeleted && r.EmployeeId == employeeId && r.CheckOutTime == null, cancellationToken);
    }

    public async Task<AttendanceRecord?> GetByEmployeeAndIdempotencyKeyAsync(
        Guid employeeId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return null;
        }

        return await _dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.EmployeeId == employeeId &&
                        (r.CheckInIdempotencyKey == idempotencyKey || r.CheckOutIdempotencyKey == idempotencyKey))
            .OrderByDescending(r => r.CheckInTime)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetByEmployeeIdAsync(
        Guid employeeId,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.EmployeeId == employeeId);

        if (startDate.HasValue)
        {
            var startUtc = startDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.CheckInTime >= startUtc);
        }

        if (endDate.HasValue)
        {
            var endUtc = endDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.CheckInTime < endUtc);
        }

        return await query
            .OrderByDescending(r => r.CheckInTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetByOrganizationIdAsync(
        Guid organizationId,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        Guid? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.OrganizationId == organizationId);

        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
        {
            query = query.Where(r => r.EmployeeId == employeeId.Value);
        }

        if (startDate.HasValue)
        {
            var startUtc = startDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.CheckInTime >= startUtc);
        }

        if (endDate.HasValue)
        {
            var endUtc = endDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.CheckInTime < endUtc);
        }

        return await query
            .OrderByDescending(r => r.CheckInTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetByEmployeeBetweenUtcAsync(
        Guid employeeId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.EmployeeId == employeeId &&
                        (r.EffectiveCheckInTimeUtc ?? r.CheckInTime) >= startUtc &&
                        (r.EffectiveCheckInTimeUtc ?? r.CheckInTime) < endUtc)
            .OrderBy(r => r.CheckInTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttendanceRecord>> GetForDetectionAsync(
        Guid? organizationId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(r => !r.IsDeleted &&
                        (r.EffectiveCheckInTimeUtc ?? r.CheckInTime) >= startUtc &&
                        (r.EffectiveCheckInTimeUtc ?? r.CheckInTime) < endUtc);

        if (organizationId.HasValue && organizationId.Value != Guid.Empty)
        {
            query = query.Where(r => r.OrganizationId == organizationId.Value);
        }

        return await query
            .OrderBy(r => r.CheckInTime)
            .ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<AttendanceRecord>> GetIncompleteByOrganizationIdAsync(
        Guid organizationId,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        Guid? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        return GetIncompleteCoreAsync(organizationId, startDate, endDate, employeeId, cancellationToken);
    }

    public Task<IReadOnlyList<AttendanceRecord>> GetIncompleteByOrganizationAsync(
        Guid organizationId,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        Guid? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        return GetIncompleteCoreAsync(organizationId, startDate, endDate, employeeId, cancellationToken);
    }

    public Task<IReadOnlyList<AttendanceRecord>> GetIncompleteAttendanceByOrganizationIdAsync(
        Guid organizationId,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        Guid? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        return GetIncompleteCoreAsync(organizationId, startDate, endDate, employeeId, cancellationToken);
    }

    private async Task<IReadOnlyList<AttendanceRecord>> GetIncompleteCoreAsync(
        Guid organizationId,
        DateOnly? startDate,
        DateOnly? endDate,
        Guid? employeeId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(r => !r.IsDeleted && r.OrganizationId == organizationId && r.CheckOutTime == null);

        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
        {
            query = query.Where(r => r.EmployeeId == employeeId.Value);
        }

        if (startDate.HasValue || endDate.HasValue)
        {
            var effectiveStart = startDate ?? endDate!.Value;
            var effectiveEnd = endDate ?? startDate!.Value;

            var (startUtc, _) = TimezoneHelper.GetIranLocalDateUtcRange(effectiveStart);
            var (_, endUtc) = TimezoneHelper.GetIranLocalDateUtcRange(effectiveEnd);

            query = query.Where(r => r.CheckInTime >= startUtc && r.CheckInTime < endUtc);
        }

        return await query
            .OrderByDescending(r => r.CheckInTime)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(AttendanceRecord record, CancellationToken cancellationToken = default)
    {
        await _dbContext.AttendanceRecords.AddAsync(record, cancellationToken);
    }

    public Task UpdateAsync(AttendanceRecord record, CancellationToken cancellationToken = default)
    {
        _dbContext.AttendanceRecords.Update(record);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // The filtered unique indexes guarantee one open check-in per employee and one record per
            // idempotency key. A concurrent request that lost the race is reported as a duplicate instead of
            // surfacing a database error.
            throw new AttendanceScanException(
                AttendanceErrorCodes.DuplicateAttendance,
                "این تردد هم‌زمان با درخواست دیگری ثبت شده است. لطفاً وضعیت تردد خود را بررسی کنید.",
                409);
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        const int DuplicateKey = 2601;
        const int UniqueConstraint = 2627;

        return exception.InnerException is SqlException sqlException &&
               (sqlException.Number == DuplicateKey || sqlException.Number == UniqueConstraint);
    }
}
