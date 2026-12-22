using System.Security.Claims;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Organization.API.Controllers;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.UseCases.CreateEmployee;
using AriaHR.Modules.Organization.Application.UseCases.GetEmployees;
using AriaHR.Modules.Organization.Domain.Enums;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Services;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

/// <summary>
/// Covers employee editing, deletion and profile image lifecycle, which had no
/// coverage while the creation flow did.
/// </summary>
public class EmployeeManagementTests
{
    private static readonly byte[] JpegBytes = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };
    private static readonly byte[] PngBytes = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };

    private static (OrganizationDbContext OrgDb, IdentityDbContext IdentityDb) GetInMemoryDbContexts()
    {
        string dbName = Guid.NewGuid().ToString();

        var orgOptions = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName: dbName)
            .Options;

        return (new OrganizationDbContext(orgOptions), new IdentityDbContext(identityOptions));
    }

    private static async Task SeedEmployeeRoleAsync(IdentityDbContext identityDb)
    {
        identityDb.Roles.Add(new Role
        {
            Id = Guid.NewGuid(),
            Name = "Employee",
            Description = "Employee Role",
            CreatedAtUtc = DateTime.UtcNow
        });
        await identityDb.SaveChangesAsync();
    }

    private static async Task<Guid> SeedOrganizationAsync(OrganizationDbContext orgDb, string code)
    {
        var orgId = Guid.NewGuid();
        orgDb.Organizations.Add(new Domain.Entities.Organization
        {
            Id = orgId,
            Name = $"Hospital {code}",
            Code = code,
            OrganizationType = OrganizationType.Clinic,
            IsActive = true
        });
        await orgDb.SaveChangesAsync();
        return orgId;
    }

    private static IFormFile CreateMockFormFile(byte[] content, string fileName, string contentType)
    {
        return new FormFile(new MemoryStream(content), 0, content.Length, "ProfileImage", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    private static CreateEmployeeRequest CreateRequest(
        string phoneNumber,
        string nationalCode,
        string personnelCode,
        IFormFile? image = null)
    {
        return new CreateEmployeeRequest
        {
            FirstName = "Test",
            LastName = "Employee",
            PhoneNumber = phoneNumber,
            PersonnelCode = personnelCode,
            NationalCode = nationalCode,
            BirthDate = new DateOnly(1990, 1, 1),
            HireDate = new DateOnly(2020, 1, 1),
            ProfileImage = image
        };
    }

    private static UpdateEmployeeRequest CreateUpdateRequest(
        EmployeeDto employee,
        IFormFile? image = null,
        bool removeProfileImage = false,
        Guid? organizationId = null,
        string? nationalCode = null)
    {
        return new UpdateEmployeeRequest
        {
            OrganizationId = organizationId,
            PersonnelCode = employee.PersonnelCode,
            NationalCode = nationalCode ?? employee.NationalCode,
            BirthDate = employee.BirthDate,
            HireDate = employee.HireDate,
            Gender = employee.Gender,
            IsActive = employee.IsActive,
            RemoveProfileImage = removeProfileImage,
            ProfileImage = image
        };
    }

    [Fact]
    public async Task CreateEmployee_WithPersianDigitNationalCode_StoresCanonicalDigitsAndRejectsAsciiDuplicate()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "FA-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230001", "۱۲۳۴۵۶۷۸۹۰", "P-FA-1"),
            orgId,
            Guid.NewGuid());

        Assert.Equal("1234567890", created.NationalCode);

        var stored = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == created.Id);
        Assert.Equal("1234567890", stored.NationalCode);

        var duplicate = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230002", "1234567890", "P-FA-2"),
            orgId,
            Guid.NewGuid()));

        Assert.Contains("کد ملی", duplicate.Message);
        Assert.Equal(1, await orgDb.Employees.CountAsync());
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345abcde")]
    [InlineData("12345678901")]
    public async Task CreateEmployee_WithInvalidNationalCode_ThrowsArgumentException(string nationalCode)
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "NC-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230010", nationalCode, "P-NC-1"),
            orgId,
            Guid.NewGuid()));

        Assert.Equal(0, await orgDb.Employees.CountAsync());
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abc-def")]
    [InlineData("1234567890123456")]
    public async Task CreateEmployee_WithUnusablePhoneNumber_ThrowsArgumentException(string phoneNumber)
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "PH-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateEmployeeWithUserAsync(
            CreateRequest(phoneNumber, "1234567890", "P-PH-1"),
            orgId,
            Guid.NewGuid()));

        Assert.Equal(0, await orgDb.Employees.CountAsync());
    }

    [Theory]
    [InlineData("02188887766", "02188887766")]
    [InlineData("021-8888-7766", "02188887766")]
    [InlineData("+98 912 123 4567", "09121234567")]
    [InlineData("+44 20 7946 0958", "442079460958")]
    public async Task CreateEmployee_WithLandlineOrInternationalPhone_StoresNormalizedValue(string input, string expected)
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "PH-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest(input, "1234567890", "P-PH-2"),
            orgId,
            Guid.NewGuid());

        Assert.Equal(expected, created.PhoneNumber);

        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.Equal(expected, storedUser.PhoneNumber);
    }

    [Fact]
    public async Task CreateEmployee_WithLandlineDuplicateInAnotherFormat_ThrowsArgumentException()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "PH-03");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        await service.CreateEmployeeWithUserAsync(
            CreateRequest("021-8888-7766", "1234567890", "P-PH-3"),
            orgId,
            Guid.NewGuid());

        var duplicate = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateEmployeeWithUserAsync(
            CreateRequest("۰۲۱۸۸۸۸۷۷۶۶", "1234567891", "P-PH-4"),
            orgId,
            Guid.NewGuid()));

        Assert.Contains("شماره", duplicate.Message);
        Assert.Equal(1, await orgDb.Employees.CountAsync());
    }

    [Fact]
    public async Task UpdateEmployee_WhenRequestReassignsOrganization_ThrowsAndKeepsOriginalOrganization()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "UP-01");
        var otherOrgId = await SeedOrganizationAsync(orgDb, "UP-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var employee = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230020", "1234567890", "P-UP-1"),
            orgId,
            Guid.NewGuid());

        var request = CreateUpdateRequest(employee, organizationId: otherOrgId);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateEmployeeAsync(employee.Id, request, Guid.NewGuid(), true, null));

        Assert.Contains("سازمان", ex.Message);

        var stored = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == employee.Id);
        Assert.Equal(orgId, stored.OrganizationId);
    }

    [Theory]
    [InlineData("12345abcde")]
    [InlineData("123")]
    public async Task UpdateEmployee_WithInvalidNationalCode_ThrowsArgumentException(string nationalCode)
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "UP-NC");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var employee = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230021", "1234567890", "P-UP-NC"),
            orgId,
            Guid.NewGuid());

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateEmployeeAsync(
            employee.Id,
            CreateUpdateRequest(employee, nationalCode: nationalCode),
            Guid.NewGuid(),
            true,
            null));

        var stored = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == employee.Id);
        Assert.Equal("1234567890", stored.NationalCode);
    }

    [Fact]
    public async Task UpdateEmployee_WithDuplicateNationalCodeOfAnotherEmployee_ThrowsArgumentException()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "UP-DUP");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var first = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230022", "1234567890", "P-UP-A"),
            orgId,
            Guid.NewGuid());

        var second = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230023", "1234567891", "P-UP-B"),
            orgId,
            Guid.NewGuid());

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateEmployeeAsync(
            second.Id,
            CreateUpdateRequest(second, nationalCode: first.NationalCode),
            Guid.NewGuid(),
            true,
            null));
    }

    [Fact]
    public async Task UpdateEmployee_WithNewImage_ReplacesStoredPhotoAndKeepsProfileImageUrl()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "IMG-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230030", "1234567890", "P-IMG-1", CreateMockFormFile(JpegBytes, "first.jpeg", "image/jpeg")),
            orgId,
            Guid.NewGuid());

        Assert.NotNull(created.ProfileImageUrl);

        var updated = await service.UpdateEmployeeAsync(
            created.Id,
            CreateUpdateRequest(created, image: CreateMockFormFile(PngBytes, "second.png", "image/png")),
            Guid.NewGuid(),
            true,
            null);

        Assert.Equal(created.ProfileImageUrl, updated.ProfileImageUrl);

        var stored = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == created.Id);
        Assert.Equal(PngBytes, stored.ProfileImage);
        Assert.Equal("image/png", stored.ProfileImageContentType);
        Assert.Equal("second.png", stored.ProfileImageFileName);

        var image = await service.GetEmployeeProfileImageAsync(created.Id);
        Assert.NotNull(image);
        Assert.Equal(PngBytes, image!.ImageBytes);
        Assert.Equal("image/png", image.ContentType);
    }

    [Fact]
    public async Task UpdateEmployee_WithRemoveProfileImage_ClearsStoredPhotoAndUrl()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "IMG-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230031", "1234567890", "P-IMG-2", CreateMockFormFile(JpegBytes, "avatar.jpeg", "image/jpeg")),
            orgId,
            Guid.NewGuid());

        var updated = await service.UpdateEmployeeAsync(
            created.Id,
            CreateUpdateRequest(created, removeProfileImage: true),
            Guid.NewGuid(),
            true,
            null);

        Assert.Null(updated.ProfileImageUrl);

        var stored = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == created.Id);
        Assert.Null(stored.ProfileImage);
        Assert.Null(stored.ProfileImageContentType);
        Assert.Null(stored.ProfileImageFileName);

        Assert.Null(await service.GetEmployeeProfileImageAsync(created.Id));
    }

    [Fact]
    public async Task UpdateEmployee_WithUnsupportedImageFormat_ThrowsAndKeepsExistingPhoto()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "IMG-03");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230032", "1234567890", "P-IMG-3", CreateMockFormFile(JpegBytes, "avatar.jpeg", "image/jpeg")),
            orgId,
            Guid.NewGuid());

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateEmployeeAsync(
            created.Id,
            CreateUpdateRequest(created, image: CreateMockFormFile(JpegBytes, "avatar.gif", "image/gif")),
            Guid.NewGuid(),
            true,
            null));

        var stored = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == created.Id);
        Assert.Equal(JpegBytes, stored.ProfileImage);
        Assert.Equal("image/jpeg", stored.ProfileImageContentType);
    }

    [Fact]
    public async Task DeleteEmployee_SoftDeletesEmployeeAndUserAndHidesEmployeeFromLists()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "DEL-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);
        var actingUserId = Guid.NewGuid();

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230040", "1234567890", "P-DEL-1", CreateMockFormFile(JpegBytes, "avatar.jpeg", "image/jpeg")),
            orgId,
            actingUserId);

        await service.DeleteEmployeeAsync(created.Id, actingUserId, true, null);

        var storedEmployee = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == created.Id);
        Assert.True(storedEmployee.IsDeleted);
        Assert.False(storedEmployee.IsActive);
        Assert.NotNull(storedEmployee.DeletedAtUtc);
        Assert.Equal(actingUserId, storedEmployee.DeletedByUserId);
        Assert.Equal(actingUserId, storedEmployee.UpdatedByUserId);

        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.True(storedUser.IsDeleted);
        Assert.False(storedUser.IsActive);
        Assert.Equal(actingUserId, storedUser.DeletedByUserId);

        Assert.Empty(await service.GetEmployeesByOrganizationAsync(orgId));
        Assert.Null(await service.GetEmployeeProfileImageAsync(created.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.GetEmployeeByIdAsync(created.Id, true, null));
    }

    [Fact]
    public async Task GetEmployeesByOrganizationAsync_ReturnsOnlyLiveEmployeesOfTheRequestedOrganization()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "LIST-01");
        var otherOrgId = await SeedOrganizationAsync(orgDb, "LIST-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var mine = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230050", "1234567890", "P-LIST-1"),
            orgId,
            Guid.NewGuid());

        await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230051", "1234567891", "P-LIST-2"),
            otherOrgId,
            Guid.NewGuid());

        var list = (await service.GetEmployeesByOrganizationAsync(orgId)).ToList();
        Assert.Single(list);
        Assert.Equal(mine.Id, list[0].Id);

        await service.DeleteEmployeeAsync(mine.Id, Guid.NewGuid(), true, null);

        Assert.Empty(await service.GetEmployeesByOrganizationAsync(orgId));
        Assert.Single(await service.GetEmployeesByOrganizationAsync(otherOrgId));
    }

    [Fact]
    public async Task GetProfileImage_AsEmployee_AllowsOwnOrganizationAndForbidsForeignOrganization()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "PERM-01");
        var otherOrgId = await SeedOrganizationAsync(orgDb, "PERM-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230060", "1234567890", "P-PERM-1", CreateMockFormFile(JpegBytes, "avatar.jpeg", "image/jpeg")),
            orgId,
            Guid.NewGuid());

        var foreignController = BuildController(service, "Employee", otherOrgId);
        Assert.IsType<ForbidResult>(await foreignController.GetProfileImage(created.Id, CancellationToken.None));

        var colleagueController = BuildController(service, "Employee", orgId);
        var fileResult = Assert.IsType<FileContentResult>(await colleagueController.GetProfileImage(created.Id, CancellationToken.None));
        Assert.Equal(JpegBytes, fileResult.FileContents);
        Assert.Equal("image/jpeg", fileResult.ContentType);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-at-sign.example.com")]
    [InlineData("user@")]
    public async Task CreateEmployee_WithMalformedEmail_ThrowsArgumentException(string email)
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMAIL-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var request = CreateRequest("09121230070", "1234567890", "P-EMAIL-1");
        request.Email = email;

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateEmployeeWithUserAsync(request, orgId, Guid.NewGuid()));

        Assert.Contains("فرمت ایمیل نامعتبر است", ex.Message);
        Assert.Empty(identityDb.Users);
        Assert.Empty(orgDb.Employees);
    }

    [Fact]
    public async Task CreateEmployee_WithPersonnelCodeLongerThanColumnLength_ThrowsArgumentException()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "CODE-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var request = CreateRequest("09121230071", "1234567890", new string('P', 51));

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateEmployeeWithUserAsync(request, orgId, Guid.NewGuid()));

        Assert.Contains("کد پرسنلی نمی‌تواند بیشتر از", ex.Message);
        Assert.Empty(orgDb.Employees);
    }

    [Fact]
    public async Task UpdateEmployee_WithLongPersonnelCode_ThrowsAndKeepsStoredValue()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "CODE-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230072", "1234567890", "P-CODE-2"),
            orgId,
            Guid.NewGuid());

        var request = CreateUpdateRequest(created);
        request.PersonnelCode = new string('P', 51);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null));

        var stored = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == created.Id);
        Assert.Equal("P-CODE-2", stored.PersonnelCode);
    }

    [Fact]
    public async Task UpdateEmployee_WithoutIsActive_KeepsDeactivatedEmployeeInactive()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "STATUS-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230073", "1234567890", "P-STATUS-1"),
            orgId,
            Guid.NewGuid());

        await service.SetEmployeeActiveAsync(created.Id, false, Guid.NewGuid(), true, null);

        var request = CreateUpdateRequest(created);
        request.IsActive = null;

        var updated = await service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null);

        Assert.False(updated.IsActive);

        var storedEmployee = await orgDb.Employees.AsNoTracking().FirstAsync(e => e.Id == created.Id);
        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.False(storedEmployee.IsActive);
        Assert.False(storedUser.IsActive);
    }

    [Fact]
    public async Task UpdateEmployee_WithExplicitIsActiveTrue_ReactivatesEmployeeAndUser()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "STATUS-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230074", "1234567890", "P-STATUS-2"),
            orgId,
            Guid.NewGuid());

        await service.SetEmployeeActiveAsync(created.Id, false, Guid.NewGuid(), true, null);

        var request = CreateUpdateRequest(created);
        request.IsActive = true;

        var updated = await service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null);

        Assert.True(updated.IsActive);

        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.True(storedUser.IsActive);
    }

    [Fact]
    public async Task UpdateEmployee_WithoutEmail_SucceedsAndKeepsEmailNull()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMP-EMAIL-01");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230101", "1234567890", "P-EMAIL-U1"),
            orgId,
            Guid.NewGuid());
        Assert.Null(created.Email);

        var request = CreateUpdateRequest(created);
        request.Email = null;

        var updated = await service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null);

        Assert.Null(updated.Email);
        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.Null(storedUser.Email);
    }

    [Fact]
    public async Task UpdateEmployee_WithNullEmail_KeepsExistingEmail()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMP-EMAIL-02");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var createRequest = CreateRequest("09121230102", "1234567890", "P-EMAIL-U2");
        createRequest.Email = "existing@example.com";
        var created = await service.CreateEmployeeWithUserAsync(createRequest, orgId, Guid.NewGuid());

        var request = CreateUpdateRequest(created);
        request.Email = null;

        var updated = await service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null);

        Assert.Equal("existing@example.com", updated.Email);
        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.Equal("existing@example.com", storedUser.Email);
    }

    [Fact]
    public async Task UpdateEmployee_WithValidEmail_UpdatesEmail()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMP-EMAIL-03");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230103", "1234567890", "P-EMAIL-U3"),
            orgId,
            Guid.NewGuid());

        var request = CreateUpdateRequest(created);
        request.Email = "  New.Email@Example.com  ";

        var updated = await service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null);

        Assert.Equal("New.Email@Example.com", updated.Email);
        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.Equal("New.Email@Example.com", storedUser.Email);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateEmployee_WithEmptyOrWhitespaceEmail_ClearsEmailToNull(string? email)
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMP-EMAIL-04");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var createRequest = CreateRequest("09121230104", "1234567890", "P-EMAIL-U4");
        createRequest.Email = "old@example.com";
        var created = await service.CreateEmployeeWithUserAsync(createRequest, orgId, Guid.NewGuid());

        var request = CreateUpdateRequest(created);
        request.Email = email;

        var updated = await service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null);

        Assert.Null(updated.Email);
        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.Null(storedUser.Email);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-at-sign.example.com")]
    [InlineData("user@")]
    public async Task UpdateEmployee_WithMalformedEmail_ThrowsArgumentException(string email)
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMP-EMAIL-05");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var created = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230105", "1234567890", "P-EMAIL-U5"),
            orgId,
            Guid.NewGuid());

        var request = CreateUpdateRequest(created);
        request.Email = email;

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null));

        Assert.Equal("Email", ex.ParamName);
        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == created.UserId);
        Assert.Null(storedUser.Email);
    }

    [Fact]
    public async Task UpdateEmployee_WithDuplicateEmail_ThrowsArgumentException()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMP-EMAIL-06");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var firstRequest = CreateRequest("09121230106", "1234567890", "P-EMAIL-U6");
        firstRequest.Email = "taken@example.com";
        await service.CreateEmployeeWithUserAsync(firstRequest, orgId, Guid.NewGuid());

        var second = await service.CreateEmployeeWithUserAsync(
            CreateRequest("09121230107", "1234567891", "P-EMAIL-U7"),
            orgId,
            Guid.NewGuid());

        var request = CreateUpdateRequest(second);
        request.Email = "TAKEN@EXAMPLE.COM";

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateEmployeeAsync(second.Id, request, Guid.NewGuid(), true, null));

        Assert.Contains("این ایمیل قبلاً ثبت شده است.", ex.Message);
        Assert.Equal("Email", ex.ParamName);
        var storedUser = await identityDb.Users.AsNoTracking().FirstAsync(u => u.Id == second.UserId);
        Assert.Null(storedUser.Email);
    }

    [Fact]
    public async Task UpdateEmployee_WithOwnExistingEmail_Succeeds()
    {
        var (orgDb, identityDb) = GetInMemoryDbContexts();
        await SeedEmployeeRoleAsync(identityDb);
        var orgId = await SeedOrganizationAsync(orgDb, "EMP-EMAIL-07");
        var service = new EmployeeIdentityService(orgDb, identityDb);

        var createRequest = CreateRequest("09121230108", "1234567890", "P-EMAIL-U8");
        createRequest.Email = "own@example.com";
        var created = await service.CreateEmployeeWithUserAsync(createRequest, orgId, Guid.NewGuid());

        var request = CreateUpdateRequest(created);
        request.Email = "OWN@EXAMPLE.COM";

        var updated = await service.UpdateEmployeeAsync(created.Id, request, Guid.NewGuid(), true, null);

        Assert.NotNull(updated.Email);
        Assert.Equal("OWN@EXAMPLE.COM", updated.Email);
    }

    private static EmployeesController BuildController(
        EmployeeIdentityService identityService,
        string role,
        Guid organizationId)
    {
        var httpContext = new DefaultHttpContext();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Role, role),
            new Claim("organization_id", organizationId.ToString())
        };
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));

        var currentUserService = new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext });

        var controller = new EmployeesController(
            new CreateEmployeeUseCase(identityService),
            new GetEmployeesUseCase(identityService),
            identityService,
            currentUserService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        return controller;
    }
}
