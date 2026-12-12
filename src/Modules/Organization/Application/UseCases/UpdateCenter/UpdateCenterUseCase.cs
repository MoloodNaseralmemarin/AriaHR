using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Exceptions;
using AriaHR.Modules.Organization.Application.Helpers;
using AriaHR.Modules.Organization.Application.Repositories;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateCenter;

public class UpdateCenterUseCase : IUpdateCenterUseCase
{
    private const int NameMaxLength = 150;
    private const int CodeMaxLength = 50;
    private const int PhoneMaxLength = 20;
    private const int EmailMaxLength = 254;

    private readonly IBranchRepository _branchRepository;

    public UpdateCenterUseCase(IBranchRepository branchRepository)
    {
        _branchRepository = branchRepository ?? throw new ArgumentNullException(nameof(branchRepository));
    }

    public async Task<BranchListItemDto> ExecuteAsync(
        Guid centerId,
        UpdateBranchRequestDto request,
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

        var normalizedName = OrganizationValueNormalizer.NormalizeName(request.Name);
        var normalizedCode = OrganizationValueNormalizer.NormalizeCode(request.Code);
        var normalizedPhone = OrganizationValueNormalizer.NormalizePhone(request.Phone);
        string? normalizedEmail = null;

        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            throw new ArgumentException("نام مرکز الزامی است.", nameof(request.Name));
        }

        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            throw new ArgumentException("کد مرکز الزامی است.", nameof(request.Code));
        }

        if (normalizedName.Length > NameMaxLength)
        {
            throw new ArgumentException($"نام مرکز نمی‌تواند بیشتر از {NameMaxLength} کاراکتر باشد.", nameof(request.Name));
        }

        if (normalizedCode.Length > CodeMaxLength)
        {
            throw new ArgumentException($"کد مرکز نمی‌تواند بیشتر از {CodeMaxLength} کاراکتر باشد.", nameof(request.Code));
        }

        if (normalizedPhone is { Length: > PhoneMaxLength })
        {
            throw new ArgumentException($"شماره تماس نمی‌تواند بیشتر از {PhoneMaxLength} کاراکتر باشد.", nameof(request.Phone));
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var trimmedEmail = request.Email.Trim();
            var emailAttr = new System.ComponentModel.DataAnnotations.EmailAddressAttribute();
            int atIdx = trimmedEmail.IndexOf('@');
            if (!emailAttr.IsValid(trimmedEmail) || atIdx <= 0 || atIdx == trimmedEmail.Length - 1 || !trimmedEmail.Substring(atIdx + 1).Contains('.'))
            {
                throw new ArgumentException("فرمت ایمیل مرکز نامعتبر است.", nameof(request.Email));
            }

            if (trimmedEmail.Length > EmailMaxLength)
            {
                throw new ArgumentException($"ایمیل مرکز نمی‌تواند بیشتر از {EmailMaxLength} کاراکتر باشد.", nameof(request.Email));
            }

            normalizedEmail = trimmedEmail.ToLowerInvariant();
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
                throw new UnauthorizedAccessException("شما دسترسی به ویرایش این مرکز را ندارید.");
            }
        }

        // A stored number that does not follow the current format stays editable:
        // only a newly typed, still-invalid value is rejected.
        if (normalizedPhone != null &&
            !OrganizationValueNormalizer.IsIranianLandline(normalizedPhone) &&
            !string.Equals(
                OrganizationValueNormalizer.NormalizePhone(branch.Phone),
                normalizedPhone,
                StringComparison.Ordinal))
        {
            throw new ArgumentException("شماره تماس مرکز باید ۱۰ یا ۱۱ رقم و با ۰ شروع شود.", nameof(request.Phone));
        }

        // Uniqueness is scoped to the organization that owns the center, and the
        // center being edited is excluded so re-saving unchanged values passes.
        var snapshots = await _branchRepository.GetIdentitySnapshotsAsync(
            branch.OrganizationId,
            centerId,
            cancellationToken);

        if (snapshots.Any(snapshot => string.Equals(
                OrganizationValueNormalizer.NormalizeName(snapshot.Name),
                normalizedName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new DuplicateCenterException("مرکزی با این نام قبلاً ثبت شده است.", nameof(request.Name));
        }

        if (snapshots.Any(snapshot => string.Equals(
                OrganizationValueNormalizer.NormalizeCode(snapshot.Code),
                normalizedCode,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new DuplicateCenterException("کدی با این مقدار قبلاً برای مرکز دیگری ثبت شده است.", nameof(request.Code));
        }

        if (!string.IsNullOrWhiteSpace(normalizedPhone) &&
            snapshots.Any(snapshot =>
                !string.IsNullOrWhiteSpace(snapshot.Phone) &&
                string.Equals(
                    OrganizationValueNormalizer.NormalizePhone(snapshot.Phone),
                    normalizedPhone,
                    StringComparison.Ordinal)))
        {
            throw new DuplicateCenterException("شماره تماس وارد شده قبلاً برای مرکز دیگری ثبت شده است.", nameof(request.Phone));
        }

        if (!string.IsNullOrWhiteSpace(normalizedEmail) &&
            snapshots.Any(snapshot =>
                !string.IsNullOrWhiteSpace(snapshot.Email) &&
                string.Equals(
                    snapshot.Email.Trim(),
                    normalizedEmail,
                    StringComparison.OrdinalIgnoreCase)))
        {
            throw new DuplicateCenterException("ایمیل وارد شده قبلاً برای مرکز دیگری ثبت شده است.", nameof(request.Email));
        }

        branch.Name = normalizedName;
        branch.Code = normalizedCode;
        branch.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        branch.Phone = normalizedPhone;
        branch.Email = normalizedEmail;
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
