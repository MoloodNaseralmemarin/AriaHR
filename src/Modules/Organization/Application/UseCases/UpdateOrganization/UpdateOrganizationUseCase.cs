using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Exceptions;
using AriaHR.Modules.Organization.Application.Helpers;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Enums;

namespace AriaHR.Modules.Organization.Application.UseCases.UpdateOrganization;

public class UpdateOrganizationUseCase : IUpdateOrganizationUseCase
{
    private readonly IOrganizationRepository _organizationRepository;

    public UpdateOrganizationUseCase(IOrganizationRepository organizationRepository)
    {
        _organizationRepository = organizationRepository ?? throw new ArgumentNullException(nameof(organizationRepository));
    }

    public async Task<OrganizationDto> ExecuteAsync(
        Guid organizationId,
        UpdateOrganizationRequest request,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه مرکز الزامی است.", nameof(organizationId));
        }

        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var normalizedName = OrganizationValueNormalizer.NormalizeName(request.Name);
        var normalizedCode = OrganizationValueNormalizer.NormalizeCode(request.Code);
        var normalizedPhone = OrganizationValueNormalizer.NormalizePhone(request.Phone);

        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            throw new ArgumentException("نام مرکز الزامی است.", nameof(request.Name));
        }

        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            throw new ArgumentException("کد مرکز الزامی است.", nameof(request.Code));
        }

        if (normalizedName.Length > 150)
        {
            throw new ArgumentException("نام مرکز نمی‌تواند بیشتر از 150 کاراکتر باشد.", nameof(request.Name));
        }

        if (normalizedCode.Length > 50)
        {
            throw new ArgumentException("کد مرکز نمی‌تواند بیشتر از 50 کاراکتر باشد.", nameof(request.Code));
        }

        if (normalizedPhone is { Length: > 20 })
        {
            throw new ArgumentException("شماره تماس نمی‌تواند بیشتر از 20 کاراکتر باشد.", nameof(request.Phone));
        }

        if (!Enum.IsDefined(typeof(OrganizationType), request.Type))
        {
            throw new ArgumentException("نوع مرکز نامعتبر است.", nameof(request.Type));
        }

        var organization = await _organizationRepository.GetByIdAsync(organizationId, cancellationToken);
        if (organization == null)
        {
            throw new KeyNotFoundException("مرکز مورد نظر یافت نشد.");
        }

        // A stored number that does not follow the current format stays editable:
        // only a newly typed, still-invalid value is rejected.
        if (normalizedPhone != null &&
            !OrganizationValueNormalizer.IsIranianLandline(normalizedPhone) &&
            !string.Equals(
                OrganizationValueNormalizer.NormalizePhone(organization.Phone),
                normalizedPhone,
                StringComparison.Ordinal))
        {
            throw new ArgumentException("شماره تماس مرکز باید ۱۰ یا ۱۱ رقم و با ۰ شروع شود.", nameof(request.Phone));
        }

        var snapshots = await _organizationRepository.GetIdentitySnapshotsAsync(organizationId, cancellationToken);

        if (snapshots.Any(snapshot =>
                string.Equals(
                    OrganizationValueNormalizer.NormalizeName(snapshot.Name),
                    normalizedName,
                    StringComparison.OrdinalIgnoreCase)))
        {
            throw new DuplicateCenterException("مرکزی با این نام قبلاً ثبت شده است.", nameof(request.Name));
        }

        if (snapshots.Any(snapshot =>
                string.Equals(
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

        organization.Name = normalizedName;
        organization.Code = normalizedCode;
        organization.OrganizationType = request.Type;
        organization.NationalIdentifier = string.IsNullOrWhiteSpace(request.NationalIdentifier)
            ? null
            : request.NationalIdentifier.Trim();
        organization.Phone = normalizedPhone;
        organization.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        organization.UpdatedAtUtc = DateTime.UtcNow;
        organization.UpdatedByUserId = currentUserId;

        await _organizationRepository.SaveChangesAsync(cancellationToken);

        return new OrganizationDto
        {
            Id = organization.Id,
            Name = organization.Name,
            Code = organization.Code,
            OrganizationType = organization.OrganizationType,
            NationalIdentifier = organization.NationalIdentifier,
            Phone = organization.Phone,
            Address = organization.Address,
            ManagerFirstName = organization.ManagerFirstName,
            ManagerLastName = organization.ManagerLastName,
            ManagerMobile = organization.ManagerMobile,
            IsActive = organization.IsActive,
            DeactivationReason = organization.DeactivationReason,
            CreatedAtUtc = organization.CreatedAtUtc,
            CreatedByUserId = organization.CreatedByUserId,
            UpdatedAtUtc = organization.UpdatedAtUtc
        };
    }
}
