using System.Security.Claims;
using AriaHR.Modules.Attendance.Domain.Entities;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Services;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Services;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Services;
using AriaHR.Modules.Reporting.API.Controllers;
using AriaHR.Modules.Reporting.Application.Common;
using AriaHR.Modules.Reporting.Application.DTOs;
using AriaHR.Modules.Reporting.Application.Security;
using AriaHR.Modules.Reporting.Application.UseCases.GetIncompleteAttendance;
using AriaHR.Shared.Services;
using AriaHR.Shared.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Reporting.Tests;

public class IncompleteAttendanceTests
{
    private static int _counter;

    private static (AttendanceDbContext AttendanceDb, OrganizationDbContext OrgDb, IdentityDbContext IdentityDb) CreateDbContexts()
    {
        var databaseName = Guid.NewGuid().ToString();

        var attendanceOptions = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        var orgOptions = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        var identityOptions = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        return (new AttendanceDbContext(attendanceOptions), new OrganizationDbContext(orgOptions), new IdentityDbContext(identityOptions));
    }

    private static CurrentUserService CreateCurrentUser(string role, Guid? organizationId = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role)
        };

        if (organizationId.HasValue)
        {
            claims.Add(new Claim("organization_id", organizationId.Value.ToString()));
        }

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"))
        };

        return new CurrentUserService(new HttpContextAccessor { HttpContext = httpContext });
    }

    private static AttendanceReportsController CreateController(
        AttendanceDbContext attendanceDb,
        OrganizationDbContext orgDb,
        IdentityDbContext identityDb,
        string role,
        Guid? organizationId = null)
    {
        var scopeResolver = new ReportingOrganizationScopeResolver(CreateCurrentUser(role, organizationId));
        var attendanceReadService = new AttendanceReportingReadService(attendanceDb);
        var employeeReadService = new EmployeeReportingReadService(orgDb);
        var identityReadService = new IdentityUserReportingReadService(identityDb);
        var useCase = new GetIncompleteAttendanceUseCase(
            scopeResolver,
            attendanceReadService,
            employeeReadService,
            identityReadService);

        return new AttendanceReportsController(useCase);
    }

    private static AttendanceRecord CreateRecord(
        Guid organizationId,
        Guid employeeId,
        DateTime checkInTimeUtc,
        DateTime? checkOutTimeUtc = null,
        bool isDeleted = false)
    {
        var sequence = Interlocked.Increment(ref _counter);

        return new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            CheckInTime = checkInTimeUtc,
            CheckOutTime = checkOutTimeUtc,
            Status = checkOutTimeUtc.HasValue ? "Completed" : "CheckedIn",
            Method = "GPS_ONLY",
            IsDeleted = isDeleted,
            CreatedAtUtc = DateTime.UtcNow
        };
    }

    private static ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>> AssertOk(IActionResult actionResult)
    {
        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        return Assert.IsType<ReportResponse<ReportPage<IncompleteAttendanceReportItemDto>>>(okResult.Value);
    }

    [Fact]
    public async Task SystemAdmin_WithOrganizationFilter_ReturnsOnlyRequestedOrganization()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();
        var employeeA = Guid.NewGuid();
        var employeeB = Guid.NewGuid();

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(organizationA, employeeA, DateTime.UtcNow.AddHours(-1)),
            CreateRecord(organizationB, employeeB, DateTime.UtcNow.AddHours(-2)));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            organizationA, null, null, null, null, null, CancellationToken.None));

        Assert.Single(result.Data.Items);
        Assert.Equal(organizationA, result.Data.Items[0].OrganizationId);
        Assert.Equal(1, result.Data.TotalCount);
    }

    [Fact]
    public async Task SystemAdmin_WithoutOrganizationFilter_ReturnsAllOrganizations()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organizationA = Guid.NewGuid();
        var organizationB = Guid.NewGuid();

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(organizationA, Guid.NewGuid(), DateTime.UtcNow.AddHours(-1)),
            CreateRecord(organizationB, Guid.NewGuid(), DateTime.UtcNow.AddHours(-2)));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            null, null, null, null, null, null, CancellationToken.None));

        Assert.Equal(2, result.Data.TotalCount);
        Assert.Equal(2, result.Data.Items.Count);
    }

    [Fact]
    public async Task CenterManager_WithoutOrganizationFilter_ReturnsOwnOrganizationOnly()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(ownOrganization, Guid.NewGuid(), DateTime.UtcNow.AddHours(-1)),
            CreateRecord(otherOrganization, Guid.NewGuid(), DateTime.UtcNow.AddHours(-2)));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "CenterManager", ownOrganization);

        var result = AssertOk(await controller.GetIncompleteAttendance(
            null, null, null, null, null, null, CancellationToken.None));

        Assert.Single(result.Data.Items);
        Assert.All(result.Data.Items, item => Assert.Equal(ownOrganization, item.OrganizationId));
    }

    [Fact]
    public async Task CenterManager_RequestingOtherOrganization_ReturnsForbid()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var ownOrganization = Guid.NewGuid();
        var otherOrganization = Guid.NewGuid();

        attendanceDb.AttendanceRecords.Add(CreateRecord(otherOrganization, Guid.NewGuid(), DateTime.UtcNow.AddHours(-1)));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "CenterManager", ownOrganization);

        var actionResult = await controller.GetIncompleteAttendance(
            otherOrganization, null, null, null, null, null, CancellationToken.None);

        Assert.IsType<ForbidResult>(actionResult);
    }

    [Fact]
    public async Task CenterManager_WithoutOrganizationClaim_ReturnsForbid()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        attendanceDb.AttendanceRecords.Add(CreateRecord(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow.AddHours(-1)));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "CenterManager");

        var actionResult = await controller.GetIncompleteAttendance(
            null, null, null, null, null, null, CancellationToken.None);

        Assert.IsType<ForbidResult>(actionResult);
    }

    [Fact]
    public async Task ExcludesCompletedAttendanceRecords()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organization = Guid.NewGuid();
        var employee = Guid.NewGuid();

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(organization, employee, DateTime.UtcNow.AddHours(-1), null),
            CreateRecord(organization, employee, DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1)));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            organization, null, null, null, null, null, CancellationToken.None));

        Assert.Single(result.Data.Items);
    }

    [Fact]
    public async Task ExcludesSoftDeletedRecords()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organization = Guid.NewGuid();

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(organization, Guid.NewGuid(), DateTime.UtcNow.AddHours(-1)),
            CreateRecord(organization, Guid.NewGuid(), DateTime.UtcNow.AddHours(-2), isDeleted: true));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            organization, null, null, null, null, null, CancellationToken.None));

        Assert.Single(result.Data.Items);
    }

    [Fact]
    public async Task DateRangeFiltering_ReturnsOnlyRecordsInRange()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organization = Guid.NewGuid();

        var inRange = DateTime.UtcNow.AddDays(-2);
        var outOfRange = DateTime.UtcNow.AddDays(-10);

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(organization, Guid.NewGuid(), inRange),
            CreateRecord(organization, Guid.NewGuid(), outOfRange));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5));
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow);

        var result = AssertOk(await controller.GetIncompleteAttendance(
            organization, startDate, endDate, null, null, null, CancellationToken.None));

        Assert.Single(result.Data.Items);
    }

    [Fact]
    public async Task IranTimezoneBoundary_ExcludesPreviousDayRecord()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organization = Guid.NewGuid();
        var localDate = new DateOnly(2026, 1, 2);

        var startUtc = TimezoneHelper.ConvertIranLocalDateToUtcStart(localDate);
        var justBefore = startUtc.AddMinutes(-1);
        var justAfter = startUtc.AddMinutes(1);

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(organization, Guid.NewGuid(), justBefore),
            CreateRecord(organization, Guid.NewGuid(), justAfter));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            organization, localDate, localDate, null, null, null, CancellationToken.None));

        Assert.Single(result.Data.Items);
    }

    [Fact]
    public async Task Pagination_ReturnsCorrectPages()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organization = Guid.NewGuid();

        for (int i = 0; i < 5; i++)
        {
            attendanceDb.AttendanceRecords.Add(CreateRecord(organization, Guid.NewGuid(), DateTime.UtcNow.AddMinutes(-i)));
        }
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var firstPage = AssertOk(await controller.GetIncompleteAttendance(
            organization, null, null, 1, 2, null, CancellationToken.None));
        var secondPage = AssertOk(await controller.GetIncompleteAttendance(
            organization, null, null, 2, 2, null, CancellationToken.None));
        var thirdPage = AssertOk(await controller.GetIncompleteAttendance(
            organization, null, null, 3, 2, null, CancellationToken.None));

        Assert.Equal(5, firstPage.Data.TotalCount);
        Assert.Equal(3, firstPage.Data.TotalPages);
        Assert.Equal(2, firstPage.Data.Items.Count);
        Assert.Equal(2, secondPage.Data.Items.Count);
        Assert.Single(thirdPage.Data.Items);
    }

    [Fact]
    public async Task EmptyResult_ReturnsEmptyPage()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            Guid.NewGuid(), null, null, null, null, null, CancellationToken.None));

        Assert.Empty(result.Data.Items);
        Assert.Equal(0, result.Data.TotalCount);
        Assert.Equal(0, result.Data.TotalPages);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    [InlineData(1, 101)]
    public async Task InvalidPagination_ReturnsBadRequest(int page, int pageSize)
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var actionResult = await controller.GetIncompleteAttendance(
            null, null, null, page, pageSize, null, CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.Status);
    }

    [Fact]
    public async Task InvalidDateRange_ReturnsBadRequest()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var actionResult = await controller.GetIncompleteAttendance(
            null, new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 1), null, null, null, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(actionResult);
    }

    [Fact]
    public async Task ReturnsStandardEnvelope()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organization = Guid.NewGuid();
        attendanceDb.AttendanceRecords.Add(CreateRecord(organization, Guid.NewGuid(), DateTime.UtcNow.AddHours(-1)));
        await attendanceDb.SaveChangesAsync();

        var beforeUtc = DateTime.UtcNow;
        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            organization, null, null, null, null, null, CancellationToken.None));

        Assert.Equal(TimezoneHelper.IranTimeZoneId, result.TimeZone);
        Assert.Equal(DateTimeKind.Utc, result.GeneratedAtUtc.Kind);
        Assert.InRange(result.GeneratedAtUtc, beforeUtc.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
    }

    [Fact]
    public async Task EmployeeFilter_ReturnsOnlyThatEmployee()
    {
        var (attendanceDb, orgDb, identityDb) = CreateDbContexts();
        using var _ = attendanceDb;
        using var __ = orgDb;
        using var ___ = identityDb;

        var organization = Guid.NewGuid();
        var employeeA = Guid.NewGuid();
        var employeeB = Guid.NewGuid();

        attendanceDb.AttendanceRecords.AddRange(
            CreateRecord(organization, employeeA, DateTime.UtcNow.AddHours(-1)),
            CreateRecord(organization, employeeB, DateTime.UtcNow.AddHours(-2)));
        await attendanceDb.SaveChangesAsync();

        var controller = CreateController(attendanceDb, orgDb, identityDb, "SystemAdmin");

        var result = AssertOk(await controller.GetIncompleteAttendance(
            organization, null, null, null, null, employeeA, CancellationToken.None));

        Assert.Single(result.Data.Items);
        Assert.Equal(employeeA, result.Data.Items[0].EmployeeId);
    }
}