using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;

namespace AriaHR.Modules.Requests.Application.UseCases.DeactivateLeaveCategory;

public class DeactivateLeaveCategoryUseCase : IDeactivateLeaveCategoryUseCase
{
    private readonly ILeaveCategoryRepository _repository;

    public DeactivateLeaveCategoryUseCase(ILeaveCategoryRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<LeaveCategoryDto> ExecuteAsync(
        Guid id,
        string reason,
        Guid userId,
        Guid userOrganizationId,
        bool isSystemAdmin,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("شناسه دسته‌بندی مرخصی الزامی است.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
        {
            throw new ArgumentException("دلیل غیرفعال‌سازی دسته‌بندی مرخصی الزامی است.", nameof(reason));
        }

        var category = await _repository.GetByIdAsync(id, cancellationToken);
        if (category == null)
        {
            throw new KeyNotFoundException("دسته‌بندی مرخصی مورد نظر یافت نشد.");
        }

        if (!isSystemAdmin && category.OrganizationId != userOrganizationId)
        {
            throw new UnauthorizedAccessException("شما دسترسی به تغییر وضعیت این دسته‌بندی مرخصی را ندارید.");
        }

        if (category.IsActive)
        {
            category.IsActive = false;
            category.DeactivationReason = reason.Trim();
            category.DeactivatedAtUtc = DateTime.UtcNow;
            category.DeactivatedByUserId = userId;
            category.UpdatedAtUtc = DateTime.UtcNow;
            category.UpdatedByUserId = userId;

            await _repository.UpdateAsync(category, cancellationToken);
            await _repository.SaveChangesAsync(cancellationToken);
        }

        return new LeaveCategoryDto
        {
            Id = category.Id,
            OrganizationId = category.OrganizationId,
            Name = category.Name,
            MaxDaysPerYear = category.MaxDaysPerYear,
            IsPaid = category.IsPaid,
            RequiresAttachment = category.RequiresAttachment,
            IsActive = category.IsActive,
            DeactivationReason = category.DeactivationReason,
            DeactivatedAtUtc = category.DeactivatedAtUtc,
            DeactivatedByUserId = category.DeactivatedByUserId
        };
    }
}
