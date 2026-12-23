using AriaHR.Modules.Scheduling.Application.Exceptions;
using AriaHR.Modules.Scheduling.Application.Repositories;
using AriaHR.Modules.Scheduling.Domain.Entities;
using AriaHR.Modules.Scheduling.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Scheduling.Infrastructure.Repositories;

public class ShiftRepository : IShiftRepository
{
    private readonly SchedulingDbContext _dbContext;

    public ShiftRepository(SchedulingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(Shift shift, CancellationToken cancellationToken = default)
    {
        await _dbContext.Shifts.AddAsync(shift, cancellationToken);
    }

    public async Task<Shift?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Shifts
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);
    }

    public async Task<IReadOnlyList<Shift>> GetActiveShiftsByOrganizationIdAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Shifts
            .AsNoTracking()
            .Where(s => s.OrganizationId == organizationId && s.IsActive && !s.IsDeleted)
            .OrderBy(s => s.StartTime)
            .ThenBy(s => s.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(
        string name,
        Guid organizationId,
        Guid? excludeShiftId = null,
        CancellationToken cancellationToken = default)
    {
        string normalizedName = name.Trim().ToLower();

        var query = _dbContext.Shifts
            .AsNoTracking()
            .Where(s => s.OrganizationId == organizationId &&
                        !s.IsDeleted &&
                        s.Name.Trim().ToLower() == normalizedName);

        if (excludeShiftId.HasValue && excludeShiftId.Value != Guid.Empty)
        {
            query = query.Where(s => s.Id != excludeShiftId.Value);
        }

        return await query.AnyAsync(cancellationToken);
    }

    public async Task<bool> HasNonDeletedAssignmentsAsync(Guid shiftId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ShiftAssignments
            .AsNoTracking()
            .AnyAsync(sa => sa.ShiftId == shiftId && !sa.IsDeleted, cancellationToken);
    }

    public Task UpdateAsync(Shift shift, CancellationToken cancellationToken = default)
    {
        // Entities loaded through GetByIdAsync are already tracked; only attach detached instances.
        if (_dbContext.Entry(shift).State == EntityState.Detached)
        {
            _dbContext.Shifts.Update(shift);
        }

        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ShiftConcurrencyException(
                "این شیفت هم‌زمان توسط کاربر دیگری تغییر کرده است. لطفاً اطلاعات را دوباره بارگذاری و مجدداً تلاش کنید.",
                ex);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            // The application layer checks for duplicates first; this guards the race
            // where another request stores the same shift name in the same organization.
            throw new InvalidOperationException("شیفتی با این نام در این سازمان قبلاً ثبت شده است.", ex);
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
