using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Domain.Entities;
using AriaHR.Modules.Scheduling.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Scheduling.Infrastructure.Repositories;

public class ShiftAssignmentRepository : IShiftAssignmentRepository
{
    private readonly SchedulingDbContext _dbContext;

    public ShiftAssignmentRepository(SchedulingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ShiftAssignment shiftAssignment, CancellationToken cancellationToken = default)
    {
        await _dbContext.ShiftAssignments.AddAsync(shiftAssignment, cancellationToken);
    }

    public async Task<ShiftAssignment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ShiftAssignments
            .Include(sa => sa.Shift)
            .FirstOrDefaultAsync(sa => sa.Id == id && !sa.IsDeleted, cancellationToken);
    }

    public async Task<IReadOnlyList<ShiftAssignment>> GetByEmployeeAndDateRangeAsync(
        Guid employeeId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ShiftAssignments
            .AsNoTracking()
            .Include(sa => sa.Shift)
            .Where(sa => sa.EmployeeId == employeeId &&
                        sa.Date >= startDate &&
                        sa.Date <= endDate &&
                        !sa.IsDeleted)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShiftAssignment>> GetCalendarAssignmentsAsync(
        Guid organizationId,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ShiftAssignments
            .AsNoTracking()
            .Include(sa => sa.Shift)
            .Where(sa => sa.OrganizationId == organizationId &&
                        sa.Date >= startDate &&
                        sa.Date <= endDate &&
                        !sa.IsDeleted)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShiftAssignment>> GetAllCalendarAssignmentsAsync(
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ShiftAssignments
            .AsNoTracking()
            .Include(sa => sa.Shift)
            .Where(sa => sa.Date >= startDate &&
                        sa.Date <= endDate &&
                        !sa.IsDeleted)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasAssignmentOnDateAsync(
        Guid employeeId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ShiftAssignments
            .AnyAsync(sa => sa.EmployeeId == employeeId &&
                            sa.Date == date &&
                            !sa.IsDeleted, cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // The filtered unique index (EmployeeId, Date) WHERE IsDeleted = 0 guards the
            // race where another request assigns the same employee and date first.
            throw new InvalidOperationException("برای این کارمند در این تاریخ قبلاً شیفت ثبت شده است.", ex);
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
