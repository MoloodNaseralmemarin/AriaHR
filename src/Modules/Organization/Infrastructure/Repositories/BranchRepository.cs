using AriaHR.Modules.Organization.Application.Exceptions;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AriaHR.Modules.Organization.Infrastructure.Repositories;

public class BranchRepository : IBranchRepository
{
    private readonly OrganizationDbContext _dbContext;

    public BranchRepository(OrganizationDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<Branch?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Branches
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted, cancellationToken);
    }

    public async Task<IReadOnlyList<Branch>> GetByOrganizationIdAsync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Branches
            .AsNoTracking()
            .Where(b => b.OrganizationId == organizationId && !b.IsDeleted)
            .OrderBy(b => b.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CenterIdentitySnapshot>> GetIdentitySnapshotsAsync(
        Guid organizationId,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Branches
            .AsNoTracking()
            .Where(b => b.OrganizationId == organizationId
                        && !b.IsDeleted
                        && (!excludeId.HasValue || b.Id != excludeId.Value))
            .Select(b => new CenterIdentitySnapshot(b.Id, b.Name, b.Code, b.Phone, b.Email))
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Branch branch, CancellationToken cancellationToken = default)
    {
        if (branch == null) throw new ArgumentNullException(nameof(branch));
        await _dbContext.Branches.AddAsync(branch, cancellationToken);
    }

    public Task UpdateAsync(Branch branch, CancellationToken cancellationToken = default)
    {
        if (branch == null) throw new ArgumentNullException(nameof(branch));
        _dbContext.Branches.Update(branch);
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
            // The application layer already checks for duplicates; this guards the
            // race where another request inserts the same value first.
            throw CreateDuplicateException(ex);
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        var message = exception.InnerException?.Message ?? exception.Message;
        return message.Contains("IX_Branches_", StringComparison.OrdinalIgnoreCase);
    }

    private static DuplicateCenterException CreateDuplicateException(DbUpdateException exception)
    {
        var message = exception.InnerException?.Message ?? exception.Message;

        if (message.Contains("IX_Branches_OrganizationId_Name", StringComparison.OrdinalIgnoreCase))
        {
            return new DuplicateCenterException("مرکزی با این نام قبلاً ثبت شده است.", "Name", exception);
        }

        if (message.Contains("IX_Branches_OrganizationId_Code", StringComparison.OrdinalIgnoreCase))
        {
            return new DuplicateCenterException("کدی با این مقدار قبلاً برای مرکز دیگری ثبت شده است.", "Code", exception);
        }

        if (message.Contains("IX_Branches_OrganizationId_Email", StringComparison.OrdinalIgnoreCase))
        {
            return new DuplicateCenterException("ایمیل وارد شده قبلاً برای مرکز دیگری ثبت شده است.", "Email", exception);
        }

        return new DuplicateCenterException("نام، کد یا ایمیل مرکز با مرکز دیگری یکسان است.", "Name", exception);
    }
}
