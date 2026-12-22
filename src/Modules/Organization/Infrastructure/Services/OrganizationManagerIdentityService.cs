using System.ComponentModel.DataAnnotations;
using AriaHR.Modules.Identity.Application.Common;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Exceptions;
using AriaHR.Modules.Organization.Application.Helpers;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AriaHR.Modules.Organization.Infrastructure.Services;

public class OrganizationManagerIdentityService : IOrganizationManagerIdentityService
{
    private readonly OrganizationDbContext _organizationDbContext;
    private readonly IdentityDbContext _identityDbContext;

    public OrganizationManagerIdentityService(
        OrganizationDbContext organizationDbContext,
        IdentityDbContext identityDbContext)
    {
        _organizationDbContext = organizationDbContext ?? throw new ArgumentNullException(nameof(organizationDbContext));
        _identityDbContext = identityDbContext ?? throw new ArgumentNullException(nameof(identityDbContext));
    }

    public async Task<OrganizationDto> CreateOrganizationWithManagerAsync(
        CreateOrganizationRequest request,
        Guid createdByUserId,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var normalizedName = OrganizationValueNormalizer.NormalizeName(request.Name);
        var normalizedCode = OrganizationValueNormalizer.NormalizeCode(request.Code);
        var normalizedCenterPhone = OrganizationValueNormalizer.NormalizePhone(request.Phone);

        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            throw new ArgumentException("نام سازمان الزامی است.", nameof(request.Name));
        }

        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            throw new ArgumentException("کد سازمان الزامی است.", nameof(request.Code));
        }

        if (normalizedCenterPhone != null && !OrganizationValueNormalizer.IsIranianLandline(normalizedCenterPhone))
        {
            throw new ArgumentException("شماره تماس مرکز باید ۱۰ یا ۱۱ رقم و با ۰ شروع شود.", nameof(request.Phone));
        }

        var existingIdentities = await _organizationDbContext.Organizations
            .AsNoTracking()
            .Where(organization => !organization.IsDeleted)
            .Select(organization => new { organization.Name, organization.Code, organization.Phone })
            .ToListAsync(cancellationToken);

        if (existingIdentities.Any(organization => string.Equals(
                OrganizationValueNormalizer.NormalizeName(organization.Name),
                normalizedName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new DuplicateCenterException("مرکزی با این نام قبلاً ثبت شده است.", nameof(request.Name));
        }

        if (existingIdentities.Any(organization => string.Equals(
                OrganizationValueNormalizer.NormalizeCode(organization.Code),
                normalizedCode,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new DuplicateCenterException("کدی با این مقدار قبلاً برای مرکز دیگری ثبت شده است.", nameof(request.Code));
        }

        if (!string.IsNullOrWhiteSpace(normalizedCenterPhone) &&
            existingIdentities.Any(organization =>
                !string.IsNullOrWhiteSpace(organization.Phone) &&
                string.Equals(
                    OrganizationValueNormalizer.NormalizePhone(organization.Phone),
                    normalizedCenterPhone,
                    StringComparison.Ordinal)))
        {
            throw new DuplicateCenterException("شماره تماس وارد شده قبلاً برای مرکز دیگری ثبت شده است.", nameof(request.Phone));
        }

        if (!Enum.IsDefined(typeof(OrganizationType), request.Type))
        {
            throw new ArgumentException("نوع سازمان نامعتبر است.", nameof(request.Type));
        }

        if (string.IsNullOrWhiteSpace(request.ManagerFirstName))
        {
            throw new ArgumentException("نام مدیر الزامی است.", nameof(request.ManagerFirstName));
        }

        if (string.IsNullOrWhiteSpace(request.ManagerLastName))
        {
            throw new ArgumentException("نام خانوادگی مدیر الزامی است.", nameof(request.ManagerLastName));
        }

        if (string.IsNullOrWhiteSpace(request.ManagerMobile))
        {
            throw new ArgumentException("شماره موبایل مدیر الزامی است.", nameof(request.ManagerMobile));
        }

        string normalizedMobile = MobileNumberNormalizer.Normalize(request.ManagerMobile);
        if (!OrganizationValueNormalizer.IsIranianMobile(normalizedMobile))
        {
            throw new ArgumentException("شماره موبایل مدیر باید ۱۱ رقم و با ۰۹ شروع شود.", nameof(request.ManagerMobile));
        }

        // Email is optional: the mobile number is the primary identifier. Null, empty and
        // whitespace become null; a provided address must still have a valid format.
        string? normalizedEmail = EmailNormalizer.Normalize(request.ManagerEmail);
        if (normalizedEmail != null && !new EmailAddressAttribute().IsValid(normalizedEmail))
        {
            throw new ArgumentException("فرمت ایمیل مدیر مرکز نامعتبر است.", nameof(request.ManagerEmail));
        }

        // 1. Resolve CenterManager role early before beginning transactions or modifying persistent data
        var centerManagerRole = await _identityDbContext.Roles
            .FirstOrDefaultAsync(r => r.Name == "CenterManager", cancellationToken);

        if (centerManagerRole == null)
        {
            throw new InvalidOperationException("Role 'CenterManager' does not exist in the database.");
        }

        // 2. Find existing user with manager mobile
        var existingUser = await _identityDbContext.Users
            .FirstOrDefaultAsync(u => u.PhoneNumber == normalizedMobile, cancellationToken);

        var orgId = Guid.NewGuid();

        if (existingUser != null && existingUser.OrganizationId.HasValue && existingUser.OrganizationId.Value != orgId)
        {
            throw new DuplicateCenterException("کاربری با این شماره موبایل قبلاً به سازمان دیگری اختصاص یافته است.", nameof(request.ManagerMobile));
        }

        // 3. Duplicate email check across non-deleted users, excluding matched existing user.
        // It only runs when an address was supplied, so managers without an email stay valid.
        if (normalizedEmail != null)
        {
            string lowerEmail = normalizedEmail.ToLowerInvariant();
            var isDuplicateEmail = await _identityDbContext.Users
                .AnyAsync(u => !u.IsDeleted &&
                               u.Email != null &&
                               u.Email.ToLower() == lowerEmail &&
                               (existingUser == null || u.Id != existingUser.Id), cancellationToken);

            if (isDuplicateEmail)
            {
                throw new DuplicateCenterException("این ایمیل قبلاً برای کاربر دیگری ثبت شده است.", nameof(request.ManagerEmail));
            }
        }

        bool isRelational = _organizationDbContext.Database.IsRelational() && _identityDbContext.Database.IsRelational();

        IDbContextTransaction? transaction = null;
        if (isRelational)
        {
            await _organizationDbContext.Database.OpenConnectionAsync(cancellationToken);
            var connection = _organizationDbContext.Database.GetDbConnection();
            transaction = await _organizationDbContext.Database.BeginTransactionAsync(cancellationToken);

            _identityDbContext.Database.SetDbConnection(connection);
            _identityDbContext.Database.UseTransaction(transaction.GetDbTransaction());
        }

        try
        {
            // 4. Create Organization
            var organization = new Domain.Entities.Organization
            {
                Id = orgId,
                Name = normalizedName,
                Code = normalizedCode,
                OrganizationType = request.Type,
                NationalIdentifier = request.NationalIdentifier?.Trim(),
                Phone = normalizedCenterPhone,
                Address = request.Address?.Trim(),
                ManagerFirstName = request.ManagerFirstName.Trim(),
                ManagerLastName = request.ManagerLastName.Trim(),
                ManagerMobile = normalizedMobile,
                IsActive = request.IsActive,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserId = createdByUserId
            };

            await _organizationDbContext.Organizations.AddAsync(organization, cancellationToken);
            await _organizationDbContext.SaveChangesAsync(cancellationToken);

            var now = DateTime.UtcNow;

            if (existingUser != null)
            {
                // Case A & B: User has no organization or belongs to this organization
                if (!existingUser.OrganizationId.HasValue)
                {
                    existingUser.OrganizationId = organization.Id;
                }

                if (!string.IsNullOrWhiteSpace(request.ManagerFirstName))
                {
                    existingUser.FirstName = request.ManagerFirstName.Trim();
                }

                if (!string.IsNullOrWhiteSpace(request.ManagerLastName))
                {
                    existingUser.LastName = request.ManagerLastName.Trim();
                }

                // An omitted email must not erase the address already stored on the user.
                if (normalizedEmail != null)
                {
                    existingUser.Email = normalizedEmail;
                }

                existingUser.IsActive = true;

                // Ensure CenterManager role is assigned
                bool hasRole = await _identityDbContext.UserRoles
                    .AnyAsync(ur => ur.UserId == existingUser.Id && ur.RoleId == centerManagerRole.Id, cancellationToken);

                if (!hasRole)
                {
                    var userRole = new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = existingUser.Id,
                        RoleId = centerManagerRole.Id,
                        CreatedAtUtc = now,
                        CreatedByUserId = createdByUserId
                    };

                    await _identityDbContext.UserRoles.AddAsync(userRole, cancellationToken);
                }
            }
            else
            {
                // Create new User using Manager information
                var user = new User
                {
                    Id = Guid.NewGuid(),
                    FirstName = request.ManagerFirstName.Trim(),
                    LastName = request.ManagerLastName.Trim(),
                    PhoneNumber = normalizedMobile,
                    Email = normalizedEmail,
                    OrganizationId = organization.Id,
                    IsActive = true,
                    CreatedAtUtc = now,
                    CreatedByUserId = createdByUserId
                };

                await _identityDbContext.Users.AddAsync(user, cancellationToken);

                var userRole = new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = user.Id,
                    RoleId = centerManagerRole.Id,
                    CreatedAtUtc = now,
                    CreatedByUserId = createdByUserId
                };

                await _identityDbContext.UserRoles.AddAsync(userRole, cancellationToken);
            }

            await _identityDbContext.SaveChangesAsync(cancellationToken);

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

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
                AttendanceMethod = organization.AttendanceMethod,
                IsActive = organization.IsActive,
                CreatedAtUtc = organization.CreatedAtUtc,
                CreatedByUserId = organization.CreatedByUserId
            };
        }
        catch (DbUpdateException ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            if (ex.InnerException?.Message.Contains("IX_Organizations_Name") == true ||
                ex.Message.Contains("IX_Organizations_Name"))
            {
                throw new DuplicateCenterException("مرکزی با این نام قبلاً ثبت شده است.", nameof(request.Name), ex);
            }

            if (ex.InnerException?.Message.Contains("IX_Organizations_Code") == true ||
                ex.Message.Contains("IX_Organizations_Code"))
            {
                throw new DuplicateCenterException("کدی با این مقدار قبلاً برای مرکز دیگری ثبت شده است.", nameof(request.Code), ex);
            }

            if (ex.InnerException?.Message.Contains("IX_Organizations_Phone") == true ||
                ex.Message.Contains("IX_Organizations_Phone"))
            {
                throw new DuplicateCenterException("شماره تماس وارد شده قبلاً برای مرکز دیگری ثبت شده است.", nameof(request.Phone), ex);
            }

            if (ex.InnerException?.Message.Contains("IX_Users_PhoneNumber") == true ||
                ex.Message.Contains("IX_Users_PhoneNumber"))
            {
                throw new DuplicateCenterException("کاربری با این شماره موبایل قبلاً ثبت شده است.", nameof(request.ManagerMobile), ex);
            }

            if (ex.InnerException?.Message.Contains("IX_Users_Email") == true ||
                ex.Message.Contains("IX_Users_Email"))
            {
                throw new DuplicateCenterException("این ایمیل قبلاً برای کاربر دیگری ثبت شده است.", nameof(request.ManagerEmail), ex);
            }

            throw;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }
            throw;
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }
}
