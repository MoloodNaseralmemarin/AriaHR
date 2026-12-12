using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateCenterStatus;

public class UpdateCenterStatusUseCase : IUpdateCenterStatusUseCase
{
    private readonly IBranchRepository _branchRepository;

    public UpdateCenterStatusUseCase(IBranchRepository branchRepository)
    {
        _branchRepository = branchRepository ?? throw new ArgumentNullException(nameof(branchRepository));
    }

    public async Task<BranchListItemDto> ExecuteAsync(
        Guid centerId,
        CenterStatusUpdateRequestDto request,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (centerId == Guid.Empty)
        {
            throw new ArgumentException("شناسه مرکز الزامی است.", nameof(centerId));
        }

        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var branch = await _branchRepository.GetByIdAsync(centerId, cancellationToken);
        if (branch == null || branch.IsDeleted)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        if (!isSystemAdmin)
        {
            if (!userOrganizationId.HasValue || userOrganizationId.Value == Guid.Empty || userOrganizationId.Value != branch.OrganizationId)
            {
                throw new UnauthorizedAccessException("شما دسترسی به تغییر وضعیت این مرکز را ندارید.");
            }
        }

        branch.IsActive = request.IsActive;
        branch.UpdatedAtUtc = DateTime.UtcNow;
        branch.UpdatedByUserId = currentUserId;

        await _branchRepository.UpdateAsync(branch, cancellationToken);
        await _branchRepository.SaveChangesAsync(cancellationToken);

        return new BranchListItemDto
        {
            Id = branch.Id,
            OrganizationId = branch.OrganizationId,
            Name = branch.Name,
            Code = branch.Code,
            Address = branch.Address,
            Phone = branch.Phone,
            Email = branch.Email,
            IsActive = branch.IsActive
        };
    }
}
