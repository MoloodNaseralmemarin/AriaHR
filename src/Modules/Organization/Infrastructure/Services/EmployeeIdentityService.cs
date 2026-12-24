using AriaHR.Modules.Identity.Application.Common;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Helpers;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AriaHR.Modules.Organization.Infrastructure.Services;

public class EmployeeIdentityService : IEmployeeIdentityService
{
    private readonly OrganizationDbContext _organizationDbContext;
    private readonly IdentityDbContext _identityDbContext;
    private readonly ILeaveLookupService _leaveLookupService;

    public EmployeeIdentityService(
        OrganizationDbContext organizationDbContext,
        IdentityDbContext identityDbContext,
        ILeaveLookupService leaveLookupService = null!)
    {
        _organizationDbContext = organizationDbContext ?? throw new ArgumentNullException(nameof(organizationDbContext));
        _identityDbContext = identityDbContext ?? throw new ArgumentNullException(nameof(identityDbContext));
        _leaveLookupService = leaveLookupService;
    }

    public async Task<EmployeeDto> CreateEmployeeWithUserAsync(
        CreateEmployeeRequest request,
        Guid organizationId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.", nameof(organizationId));
        }

        if (string.IsNullOrWhiteSpace(request.FirstName))
        {
            throw new ArgumentException("نام الزامی است.", nameof(request.FirstName));
        }

        if (string.IsNullOrWhiteSpace(request.LastName))
        {
            throw new ArgumentException("نام خانوادگی الزامی است.", nameof(request.LastName));
        }

        if (string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            throw new ArgumentException("شماره موبایل الزامی است.", nameof(request.PhoneNumber));
        }

        string normalizedPhone = MobileNumberNormalizer.Normalize(request.PhoneNumber);
        if (!IsValidPhoneNumber(normalizedPhone))
        {
            throw new ArgumentException("شماره تلفن نامعتبر است.", nameof(request.PhoneNumber));
        }

        string trimmedPersonnelCode = OrganizationValueNormalizer.NormalizeCode(request.PersonnelCode);
        if (string.IsNullOrWhiteSpace(trimmedPersonnelCode))
        {
            throw new ArgumentException("کد پرسنلی الزامی است.", nameof(request.PersonnelCode));
        }

        EnsurePersonnelCodeLength(trimmedPersonnelCode);

        string trimmedNationalCode = OrganizationValueNormalizer.NormalizeCode(request.NationalCode);
        if (!IsValidNationalCode(trimmedNationalCode))
        {
            throw new ArgumentException("کد ملی باید ۱۰ رقم باشد.", nameof(request.NationalCode));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.BirthDate >= today)
        {
            throw new ArgumentException("تاریخ تولد باید در گذشته باشد.", nameof(request.BirthDate));
        }

        if (request.HireDate < request.BirthDate)
        {
            throw new ArgumentException("تاریخ استخدام نمی‌تواند قبل از تاریخ تولد باشد.", nameof(request.HireDate));
        }

        // Validate profile image if provided
        byte[]? profileImageData = null;
        string? profileImageContentType = null;
        string? profileImageFileName = null;

        if (request.ProfileImage != null && request.ProfileImage.Length > 0)
        {
            await ProfileImageValidator.ValidateAsync(request.ProfileImage, cancellationToken);
            using var ms = new MemoryStream();
            await request.ProfileImage.CopyToAsync(ms, cancellationToken);
            profileImageData = ms.ToArray();
            profileImageContentType = request.ProfileImage.ContentType;
            profileImageFileName = SanitizeFileName(request.ProfileImage.FileName);
        }

        // Pre-validations before starting transaction
        // 1. Verify organization existence
        var organizationExists = await _organizationDbContext.Organizations
            .AnyAsync(o => o.Id == organizationId && !o.IsDeleted && o.IsActive, cancellationToken);
        if (!organizationExists)
        {
            throw new ArgumentException("سازمان مورد نظر یافت نشد.");
        }

        // 2. Resolve Employee role in Identity
        var employeeRole = await _identityDbContext.Roles
            .FirstOrDefaultAsync(r => r.Name == "Employee", cancellationToken);
        if (employeeRole == null)
        {
            throw new InvalidOperationException("Role 'Employee' does not exist in the database.");
        }

        // Normalize email if provided and reject malformed addresses, matching the
        // validation already applied to manager emails in this module.
        string? normalizedEmail = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (normalizedEmail != null && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(normalizedEmail))
        {
            throw new ArgumentException("فرمت ایمیل نامعتبر است.", nameof(request.Email));
        }

        // 3. Check for existing user with normalized phone number
        var existingUser = await _identityDbContext.Users
            .FirstOrDefaultAsync(u => u.PhoneNumber == normalizedPhone, cancellationToken);
        if (existingUser != null)
        {
            throw new ArgumentException("کاربری با این شماره موبایل قبلاً ثبت شده است.");
        }

        // 3b. Check for existing user with duplicate email (case-insensitive)
        if (normalizedEmail != null)
        {
            string lowerEmail = normalizedEmail.ToLower();
            var emailExists = await _identityDbContext.Users
                .AnyAsync(u => !u.IsDeleted && u.Email != null && u.Email.ToLower() == lowerEmail, cancellationToken);
            if (emailExists)
            {
                throw new ArgumentException("این ایمیل قبلاً ثبت شده است.", nameof(request.Email));
            }
        }

        // 4. Validate duplicate NationalCode (compared in the same normalized form that is persisted)
        var nationalCodeExists = await _organizationDbContext.Employees
            .AnyAsync(e => e.NationalCode == trimmedNationalCode && !e.IsDeleted, cancellationToken);
        if (nationalCodeExists)
        {
            throw new ArgumentException("کد ملی وارد شده تکراری است.");
        }

        // 5. Validate duplicate PersonnelCode within organization
        var personnelCodeExists = await _organizationDbContext.Employees
            .AnyAsync(e => e.OrganizationId == organizationId && e.PersonnelCode == trimmedPersonnelCode && !e.IsDeleted, cancellationToken);
        if (personnelCodeExists)
        {
            throw new ArgumentException("کد پرسنلی در این سازمان تکراری است.");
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
            var now = DateTime.UtcNow;

            // Step 1: Create User
            var user = new User
            {
                Id = Guid.NewGuid(),
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                PhoneNumber = normalizedPhone,
                Email = normalizedEmail,
                Gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim(),
                OrganizationId = organizationId,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedByUserId = createdByUserId
            };

            await _identityDbContext.Users.AddAsync(user, cancellationToken);

            // Step 2: Assign Employee Role
            var userRole = new UserRole
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                RoleId = employeeRole.Id,
                CreatedAtUtc = now,
                CreatedByUserId = createdByUserId
            };

            await _identityDbContext.UserRoles.AddAsync(userRole, cancellationToken);

            // Step 3: Create Employee using generated User.Id
            var employee = new Employee
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                OrganizationId = organizationId,
                PersonnelCode = trimmedPersonnelCode,
                NationalCode = trimmedNationalCode,
                BirthDate = request.BirthDate,
                HireDate = request.HireDate,
                ProfileImage = profileImageData,
                ProfileImageContentType = profileImageContentType,
                ProfileImageFileName = profileImageFileName,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedByUserId = createdByUserId
            };

            await _organizationDbContext.Employees.AddAsync(employee, cancellationToken);

            // Step 4: Save Changes & Commit Transaction
            await _identityDbContext.SaveChangesAsync(cancellationToken);
            await _organizationDbContext.SaveChangesAsync(cancellationToken);

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return new EmployeeDto
            {
                Id = employee.Id,
                UserId = employee.UserId,
                OrganizationId = employee.OrganizationId,
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = user.PhoneNumber,
                Email = user.Email,
                PersonnelCode = employee.PersonnelCode,
                NationalCode = employee.NationalCode,
                BirthDate = employee.BirthDate,
                HireDate = employee.HireDate,
                Gender = user.Gender,
                IsActive = employee.IsActive,
                ProfileImageUrl = employee.ProfileImage != null
                    ? $"/api/organizations/employees/{employee.Id}/profile-image"
                    : null,
                CreatedAtUtc = employee.CreatedAtUtc,
                CreatedByUserId = employee.CreatedByUserId
            };
        }
        catch (DbUpdateException ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            var conflict = DescribeUniqueViolation(ex);
            if (conflict != null)
            {
                throw conflict;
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
            if (isRelational)
            {
                _identityDbContext.Database.UseTransaction(null);
            }

            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    public async Task<IEnumerable<EmployeeDto>> GetEmployeesByOrganizationAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (organizationId == Guid.Empty)
        {
            throw new ArgumentException("شناسه سازمان الزامی است.", nameof(organizationId));
        }

        // Project before materializing: the profile image column holds up to 2 MB per
        // employee and is never needed to build the list response, only whether one exists.
        var employees = await _organizationDbContext.Employees
            .AsNoTracking()
            .Where(e => e.OrganizationId == organizationId && !e.IsDeleted)
            .OrderByDescending(e => e.CreatedAtUtc)
            .Select(e => new
            {
                e.Id,
                e.UserId,
                e.OrganizationId,
                e.PersonnelCode,
                e.NationalCode,
                e.BirthDate,
                e.HireDate,
                e.IsActive,
                HasProfileImage = e.ProfileImage != null,
                e.CreatedAtUtc,
                e.CreatedByUserId
            })
            .ToListAsync(cancellationToken);

        if (!employees.Any())
        {
            return Enumerable.Empty<EmployeeDto>();
        }

        var userIds = employees.Select(e => e.UserId).Distinct().ToList();

        var users = await _identityDbContext.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id) && !u.IsDeleted)
            .ToDictionaryAsync(u => u.Id, cancellationToken);

        var employeeIds = employees.Select(e => e.Id).Distinct().ToList();
        var trustedDevices = await _identityDbContext.TrustedDevices
            .AsNoTracking()
            .Where(d => !d.IsDeleted && d.OrganizationId == organizationId && employeeIds.Contains(d.EmployeeId))
            .ToListAsync(cancellationToken);

        var devicesByEmployee = trustedDevices
            .GroupBy(d => d.EmployeeId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(d => d.CreatedAtUtc).ToList());

        Dictionary<Guid, ApprovedLeaveInfoDto> leaveStatuses = new();
        if (_leaveLookupService != null)
        {
            leaveStatuses = await _leaveLookupService.GetEmployeesApprovedLeaveStatusAsync(organizationId, DateTime.UtcNow, cancellationToken);
        }

        var result = new List<EmployeeDto>();

        foreach (var employee in employees)
        {
            users.TryGetValue(employee.UserId, out var user);
            leaveStatuses.TryGetValue(employee.Id, out var leaveInfo);

            var employeeDevices = devicesByEmployee.TryGetValue(employee.Id, out var devs)
                ? devs.Select(d => new EmployeeDeviceDto
                {
                    DeviceName = d.DeviceName,
                    DeviceType = d.Platform,
                    Status = d.Status,
                    RegisteredAtUtc = d.CreatedAtUtc,
                    RevokedAtUtc = d.RevokedAtUtc
                }).ToList()
                : new List<EmployeeDeviceDto>();

            result.Add(new EmployeeDto
            {
                Id = employee.Id,
                UserId = employee.UserId,
                OrganizationId = employee.OrganizationId,
                FirstName = user?.FirstName ?? string.Empty,
                LastName = user?.LastName ?? string.Empty,
                PhoneNumber = user?.PhoneNumber ?? string.Empty,
                Email = user?.Email,
                PersonnelCode = employee.PersonnelCode,
                NationalCode = employee.NationalCode,
                BirthDate = employee.BirthDate,
                HireDate = employee.HireDate,
                Gender = user?.Gender,
                IsActive = employee.IsActive,
                ProfileImageUrl = employee.HasProfileImage
                    ? $"/api/organizations/employees/{employee.Id}/profile-image"
                    : null,
                CreatedAtUtc = employee.CreatedAtUtc,
                CreatedByUserId = employee.CreatedByUserId,
                Devices = employeeDevices,
                IsOnApprovedLeave = leaveInfo?.IsOnApprovedLeave ?? false,
                CurrentLeaveType = leaveInfo?.LeaveType,
                LeaveStartTime = leaveInfo?.StartTime,
                LeaveEndTime = leaveInfo?.EndTime
            });
        }

        return result;
    }

    public async Task<EmployeeProfileImageResult?> GetEmployeeProfileImageAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty)
        {
            return null;
        }

        var employee = await _organizationDbContext.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == employeeId && !e.IsDeleted, cancellationToken);

        if (employee == null || employee.ProfileImage == null || employee.ProfileImage.Length == 0)
        {
            return null;
        }

        return new EmployeeProfileImageResult
        {
            EmployeeId = employee.Id,
            OrganizationId = employee.OrganizationId,
            UserId = employee.UserId,
            ImageBytes = employee.ProfileImage,
            ContentType = string.IsNullOrWhiteSpace(employee.ProfileImageContentType)
                ? "image/jpeg"
                : employee.ProfileImageContentType,
            FileName = employee.ProfileImageFileName
        };
    }

    public async Task<EmployeeDto?> GetEmployeeByIdAsync(
        Guid employeeId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("شناسه کارمند الزامی است.", nameof(employeeId));
        }

        var employee = await _organizationDbContext.Employees
            .AsNoTracking()
            .Where(e => e.Id == employeeId && !e.IsDeleted)
            .Select(e => new
            {
                e.Id,
                e.UserId,
                e.OrganizationId,
                e.PersonnelCode,
                e.NationalCode,
                e.BirthDate,
                e.HireDate,
                e.IsActive,
                HasProfileImage = e.ProfileImage != null,
                e.CreatedAtUtc,
                e.CreatedByUserId
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (employee == null)
        {
            throw new KeyNotFoundException("کارمند مورد نظر یافت نشد.");
        }

        EnsureOrganizationAccess(employee.OrganizationId, isSystemAdmin, userOrganizationId);

        var user = await _identityDbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == employee.UserId && !u.IsDeleted, cancellationToken);

        var trustedDevices = await _identityDbContext.TrustedDevices
            .AsNoTracking()
            .Where(d => !d.IsDeleted && d.OrganizationId == employee.OrganizationId && d.EmployeeId == employeeId)
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var employeeDevices = trustedDevices.Select(d => new EmployeeDeviceDto
        {
            DeviceName = d.DeviceName,
            DeviceType = d.Platform,
            Status = d.Status,
            RegisteredAtUtc = d.CreatedAtUtc,
            RevokedAtUtc = d.RevokedAtUtc
        }).ToList();

        return new EmployeeDto
        {
            Id = employee.Id,
            UserId = employee.UserId,
            OrganizationId = employee.OrganizationId,
            FirstName = user?.FirstName ?? string.Empty,
            LastName = user?.LastName ?? string.Empty,
            PhoneNumber = user?.PhoneNumber ?? string.Empty,
            Email = user?.Email,
            PersonnelCode = employee.PersonnelCode,
            NationalCode = employee.NationalCode,
            BirthDate = employee.BirthDate,
            HireDate = employee.HireDate,
            Gender = user?.Gender,
            IsActive = employee.IsActive,
            ProfileImageUrl = employee.HasProfileImage
                ? $"/api/organizations/employees/{employee.Id}/profile-image"
                : null,
            CreatedAtUtc = employee.CreatedAtUtc,
            CreatedByUserId = employee.CreatedByUserId,
            Devices = employeeDevices
        };
    }

    public async Task<EmployeeDto> UpdateEmployeeAsync(
        Guid employeeId,
        UpdateEmployeeRequest request,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var employee = await _organizationDbContext.Employees
            .FirstOrDefaultAsync(e => e.Id == employeeId && !e.IsDeleted, cancellationToken);

        if (employee == null)
        {
            throw new KeyNotFoundException("کارمند مورد نظر یافت نشد.");
        }

        EnsureOrganizationAccess(employee.OrganizationId, isSystemAdmin, userOrganizationId);

        // The employee identifier and the owning organization are not editable through
        // this endpoint: silently ignoring the field would hide a rejected reassignment.
        if (request.OrganizationId.HasValue &&
            request.OrganizationId.Value != Guid.Empty &&
            request.OrganizationId.Value != employee.OrganizationId)
        {
            throw new ArgumentException("انتقال کارمند به سازمان دیگر از این مسیر مجاز نیست.", nameof(request.OrganizationId));
        }

        string trimmedPersonnelCode = OrganizationValueNormalizer.NormalizeCode(request.PersonnelCode);
        string trimmedNationalCode = OrganizationValueNormalizer.NormalizeCode(request.NationalCode);

        if (string.IsNullOrWhiteSpace(trimmedPersonnelCode))
        {
            throw new ArgumentException("کد پرسنلی الزامی است.", nameof(request.PersonnelCode));
        }

        EnsurePersonnelCodeLength(trimmedPersonnelCode);

        if (!IsValidNationalCode(trimmedNationalCode))
        {
            throw new ArgumentException("کد ملی باید ۱۰ رقم باشد.", nameof(request.NationalCode));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.BirthDate >= today)
        {
            throw new ArgumentException("تاریخ تولد باید در گذشته باشد.", nameof(request.BirthDate));
        }

        if (request.HireDate < request.BirthDate)
        {
            throw new ArgumentException("تاریخ استخدام نمی‌تواند قبل از تاریخ تولد باشد.", nameof(request.HireDate));
        }

        var duplicateNationalCode = await _organizationDbContext.Employees
            .AnyAsync(e => e.Id != employeeId &&
                           !e.IsDeleted &&
                           e.NationalCode == trimmedNationalCode, cancellationToken);

        if (duplicateNationalCode)
        {
            throw new ArgumentException("کد ملی وارد شده تکراری است.", nameof(request.NationalCode));
        }

        var duplicatePersonnelCode = await _organizationDbContext.Employees
            .AnyAsync(e => e.Id != employeeId &&
                           !e.IsDeleted &&
                           e.OrganizationId == employee.OrganizationId &&
                           e.PersonnelCode == trimmedPersonnelCode, cancellationToken);

        if (duplicatePersonnelCode)
        {
            throw new ArgumentException("کد پرسنلی در این سازمان تکراری است.", nameof(request.PersonnelCode));
        }

        byte[]? newImageData = null;
        string? newImageContentType = null;
        string? newImageFileName = null;

        if (request.ProfileImage != null && request.ProfileImage.Length > 0)
        {
            await ProfileImageValidator.ValidateAsync(request.ProfileImage, cancellationToken);
            using var stream = new MemoryStream();
            await request.ProfileImage.CopyToAsync(stream, cancellationToken);
            newImageData = stream.ToArray();
            newImageContentType = request.ProfileImage.ContentType;
            newImageFileName = SanitizeFileName(request.ProfileImage.FileName);
        }

        var user = await _identityDbContext.Users
            .FirstOrDefaultAsync(u => u.Id == employee.UserId && !u.IsDeleted, cancellationToken);

        if (user == null)
        {
            throw new InvalidOperationException("حساب کاربری کارمند یافت نشد.");
        }

        // Email is optional. An omitted value (null) keeps the stored address so a partial
        // update cannot erase it; empty or whitespace clears it to null; a non-empty value
        // must be valid and unique among live users.
        bool shouldUpdateEmail = request.Email != null;
        string? normalizedUpdatedEmail = null;
        if (shouldUpdateEmail)
        {
            normalizedUpdatedEmail = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
            if (normalizedUpdatedEmail != null)
            {
                if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(normalizedUpdatedEmail))
                {
                    throw new ArgumentException("فرمت ایمیل نامعتبر است.", nameof(request.Email));
                }

                string lowerEmail = normalizedUpdatedEmail.ToLower();
                var duplicateEmail = await _identityDbContext.Users
                    .AnyAsync(u => !u.IsDeleted &&
                                   u.Id != user.Id &&
                                   u.Email != null &&
                                   u.Email.ToLower() == lowerEmail, cancellationToken);
                if (duplicateEmail)
                {
                    throw new ArgumentException("این ایمیل قبلاً ثبت شده است.", nameof(request.Email));
                }
            }
        }

        var now = DateTime.UtcNow;

        employee.PersonnelCode = trimmedPersonnelCode;
        employee.NationalCode = trimmedNationalCode;
        employee.BirthDate = request.BirthDate;
        employee.HireDate = request.HireDate;

        // An omitted IsActive leaves the current state untouched instead of defaulting to
        // true, so editing identity data cannot silently re-enable a suspended account.
        if (request.IsActive.HasValue)
        {
            employee.IsActive = request.IsActive.Value;
        }

        employee.UpdatedAtUtc = now;
        employee.UpdatedByUserId = currentUserId;

        if (newImageData != null)
        {
            employee.ProfileImage = newImageData;
            employee.ProfileImageContentType = newImageContentType;
            employee.ProfileImageFileName = newImageFileName;
        }
        else if (request.RemoveProfileImage)
        {
            employee.ProfileImage = null;
            employee.ProfileImageContentType = null;
            employee.ProfileImageFileName = null;
        }

        user.Gender = string.IsNullOrWhiteSpace(request.Gender) ? null : request.Gender.Trim();
        if (shouldUpdateEmail)
        {
            user.Email = normalizedUpdatedEmail;
        }

        if (request.IsActive.HasValue)
        {
            user.IsActive = request.IsActive.Value;
        }

        user.UpdatedAtUtc = now;
        user.UpdatedByUserId = currentUserId;

        await using var transaction = await BeginSharedTransactionAsync(cancellationToken);
        try
        {
            await _organizationDbContext.SaveChangesAsync(cancellationToken);
            await _identityDbContext.SaveChangesAsync(cancellationToken);
            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (DbUpdateException ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            var conflict = DescribeUniqueViolation(ex);
            if (conflict != null)
            {
                throw conflict;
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
                _identityDbContext.Database.UseTransaction(null);
            }
        }

        return MapEmployee(employee, user);
    }

    public async Task<EmployeeDto> SetEmployeeActiveAsync(
        Guid employeeId,
        bool isActive,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        var employee = await _organizationDbContext.Employees
            .FirstOrDefaultAsync(e => e.Id == employeeId && !e.IsDeleted, cancellationToken);

        if (employee == null)
        {
            throw new KeyNotFoundException("کارمند مورد نظر یافت نشد.");
        }

        EnsureOrganizationAccess(employee.OrganizationId, isSystemAdmin, userOrganizationId);

        var user = await _identityDbContext.Users
            .FirstOrDefaultAsync(u => u.Id == employee.UserId && !u.IsDeleted, cancellationToken);

        if (user == null)
        {
            throw new InvalidOperationException("حساب کاربری کارمند یافت نشد.");
        }

        var now = DateTime.UtcNow;
        employee.IsActive = isActive;
        employee.UpdatedAtUtc = now;
        employee.UpdatedByUserId = currentUserId;
        user.IsActive = isActive;
        user.UpdatedAtUtc = now;
        user.UpdatedByUserId = currentUserId;

        await using var transaction = await BeginSharedTransactionAsync(cancellationToken);
        try
        {
            await _organizationDbContext.SaveChangesAsync(cancellationToken);
            await _identityDbContext.SaveChangesAsync(cancellationToken);
            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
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
                _identityDbContext.Database.UseTransaction(null);
            }
        }

        return MapEmployee(employee, user);
    }

    public async Task DeleteEmployeeAsync(
        Guid employeeId,
        Guid currentUserId,
        bool isSystemAdmin,
        Guid? userOrganizationId,
        CancellationToken cancellationToken = default)
    {
        var employee = await _organizationDbContext.Employees
            .FirstOrDefaultAsync(e => e.Id == employeeId && !e.IsDeleted, cancellationToken);

        if (employee == null)
        {
            throw new KeyNotFoundException("کارمند مورد نظر یافت نشد.");
        }

        EnsureOrganizationAccess(employee.OrganizationId, isSystemAdmin, userOrganizationId);

        var user = await _identityDbContext.Users
            .FirstOrDefaultAsync(u => u.Id == employee.UserId && !u.IsDeleted, cancellationToken);

        var now = DateTime.UtcNow;
        employee.IsDeleted = true;
        employee.DeletedAtUtc = now;
        employee.DeletedByUserId = currentUserId;
        employee.UpdatedAtUtc = now;
        employee.UpdatedByUserId = currentUserId;
        employee.IsActive = false;

        if (user != null)
        {
            user.IsDeleted = true;
            user.DeletedAtUtc = now;
            user.DeletedByUserId = currentUserId;
            user.UpdatedAtUtc = now;
            user.UpdatedByUserId = currentUserId;
            user.IsActive = false;
        }

        await using var transaction = await BeginSharedTransactionAsync(cancellationToken);
        try
        {
            await _organizationDbContext.SaveChangesAsync(cancellationToken);
            await _identityDbContext.SaveChangesAsync(cancellationToken);
            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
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
                _identityDbContext.Database.UseTransaction(null);
            }
        }
    }

    private static bool IsValidNationalCode(string nationalCode)
    {
        return nationalCode.Length == 10 && nationalCode.All(char.IsDigit);
    }

    /// <summary>
    /// The column is nvarchar(50); a longer value would only fail at INSERT with a
    /// truncation error and surface as an unhandled 500, so it is rejected as input.
    /// </summary>
    private static void EnsurePersonnelCodeLength(string personnelCode)
    {
        if (personnelCode.Length > 50)
        {
            throw new ArgumentException("کد پرسنلی نمی‌تواند بیشتر از ۵۰ کاراکتر باشد.", "PersonnelCode");
        }
    }

    /// <summary>
    /// The account identifier, not necessarily an Iranian mobile: landlines and foreign
    /// numbers are legitimate, so only E.164-plausible digit data is required. Tighten
    /// this to ^09\d{9}$ only if the business requires SMS-reachable mobiles.
    /// </summary>
    private static bool IsValidPhoneNumber(string phoneNumber)
    {
        return phoneNumber.Length is >= 7 and <= 15 && phoneNumber.All(char.IsDigit);
    }

    // A Windows-style path keeps its backslashes on Linux, so normalize separators first.
    private static string SanitizeFileName(string? fileName)
    {
        return Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/'));
    }

    /// <summary>
    /// Maps a unique index violation to the validation error the API already returns for
    /// the same conflict, so a concurrent write cannot surface as an unhandled 500.
    /// </summary>
    private static ArgumentException? DescribeUniqueViolation(DbUpdateException exception)
    {
        string message = $"{exception.Message} {exception.InnerException?.Message}";

        if (message.Contains("IX_Users_PhoneNumber", StringComparison.Ordinal))
        {
            return new ArgumentException("کاربری با این شماره موبایل قبلاً ثبت شده است.", "PhoneNumber", exception);
        }

        if (message.Contains("IX_Users_Email", StringComparison.Ordinal))
        {
            return new ArgumentException("این ایمیل قبلاً ثبت شده است.", "Email", exception);
        }

        if (message.Contains("IX_Employees_NationalCode", StringComparison.Ordinal))
        {
            return new ArgumentException("کد ملی وارد شده تکراری است.", "NationalCode", exception);
        }

        if (message.Contains("IX_Employees_OrganizationId_PersonnelCode", StringComparison.Ordinal))
        {
            return new ArgumentException("کد پرسنلی در این سازمان تکراری است.", "PersonnelCode", exception);
        }

        return null;
    }

    private static void EnsureOrganizationAccess(
        Guid employeeOrganizationId,
        bool isSystemAdmin,
        Guid? userOrganizationId)
    {
        if (isSystemAdmin)
        {
            return;
        }

        if (!userOrganizationId.HasValue ||
            userOrganizationId.Value == Guid.Empty ||
            userOrganizationId.Value != employeeOrganizationId)
        {
            throw new UnauthorizedAccessException("شما دسترسی به این کارمند را ندارید.");
        }
    }

    private async Task<IDbContextTransaction?> BeginSharedTransactionAsync(CancellationToken cancellationToken)
    {
        if (!_organizationDbContext.Database.IsRelational() || !_identityDbContext.Database.IsRelational())
        {
            return null;
        }

        await _organizationDbContext.Database.OpenConnectionAsync(cancellationToken);
        var connection = _organizationDbContext.Database.GetDbConnection();
        var transaction = await _organizationDbContext.Database.BeginTransactionAsync(cancellationToken);

        _identityDbContext.Database.SetDbConnection(connection);
        _identityDbContext.Database.UseTransaction(transaction.GetDbTransaction());

        return transaction;
    }

    private static EmployeeDto MapEmployee(Employee employee, User? user)
    {
        return new EmployeeDto
        {
            Id = employee.Id,
            UserId = employee.UserId,
            OrganizationId = employee.OrganizationId,
            FirstName = user?.FirstName ?? string.Empty,
            LastName = user?.LastName ?? string.Empty,
            PhoneNumber = user?.PhoneNumber ?? string.Empty,
            Email = user?.Email,
            PersonnelCode = employee.PersonnelCode,
            NationalCode = employee.NationalCode,
            BirthDate = employee.BirthDate,
            HireDate = employee.HireDate,
            Gender = user?.Gender,
            IsActive = employee.IsActive,
            ProfileImageUrl = employee.ProfileImage != null
                ? $"/api/organizations/employees/{employee.Id}/profile-image"
                : null,
            CreatedAtUtc = employee.CreatedAtUtc,
            CreatedByUserId = employee.CreatedByUserId
        };
    }
}
