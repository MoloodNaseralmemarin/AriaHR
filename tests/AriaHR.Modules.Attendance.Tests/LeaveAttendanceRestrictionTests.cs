using AriaHR.Modules.Attendance.API.Controllers;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class LeaveAttendanceRestrictionTests
{
    private const double CenterLatitude = 35.6892;
    private const double CenterLongitude = 51.3890;

    private AttendanceDbContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new AttendanceDbContext(options);
    }

    private class FakeCurrentUserService : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };

        public bool IsInRole(string role) => Roles.Contains(role);

        public Guid ResolveOrganizationId(Guid? requestOrgId) => OrganizationId ?? Guid.Empty;
    }

    private class FakeEmployeeLookupService : IEmployeeLookupService
    {
        public Guid EmployeeId { get; set; } = Guid.NewGuid();
        public Guid OrganizationId { get; set; } = Guid.NewGuid();

        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>((EmployeeId, OrganizationId));
        }

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
        {
            var dict = employeeIds.ToDictionary(id => id, id => ("Test", "Employee", "Test Employee"));
            return Task.FromResult<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>>(dict);
        }
    }

    private class FakeOrganizationLookupService : IOrganizationLookupService
    {
        public AttendanceMethod Method { get; set; } = AttendanceMethod.GpsOnly;

        public Task<string?> GetOrganizationNameByIdAsync(Guid organizationId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>("Test Center");

        public Task<AttendanceMethod> GetAttendanceMethodAsync(Guid organizationId, CancellationToken cancellationToken = default)
            => Task.FromResult(Method);
    }

    private class FakeWorkLocationLookupService : IWorkLocationLookupService
    {
        public Guid OrganizationId { get; set; } = Guid.NewGuid();

        public Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(Guid workLocationId, CancellationToken cancellationToken = default)
            => Task.FromResult<WorkLocationDetailsDto?>(new WorkLocationDetailsDto(
                workLocationId,
                OrganizationId,
                "Main Site",
                (decimal)CenterLatitude,
                (decimal)CenterLongitude,
                200m,
                true,
                true,
                5));

        public Task<WorkLocationDetailsDto?> GetWorkLocationForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
            => GetWorkLocationByIdAsync(Guid.NewGuid(), cancellationToken);

        public Task<IReadOnlyList<WorkLocationDetailsDto>> GetActiveWorkLocationsForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<WorkLocationDetailsDto>>(new List<WorkLocationDetailsDto>
            {
                new(
                    Guid.NewGuid(),
                    OrganizationId,
                    "Main Site",
                    (decimal)CenterLatitude,
                    (decimal)CenterLongitude,
                    200m,
                    true,
                    true,
                    5)
            });

        public Task<QrCodeValidationResultDto> ValidateQrCodeAsync(string qrCodeToken, Guid? expectedOrganizationId = null, DateTime? nowUtc = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new QrCodeValidationResultDto(true, null, Guid.NewGuid(), Guid.NewGuid(), expectedOrganizationId, "Dynamic", null));
    }

    private class FakeScanAttendanceUseCase : IScanAttendanceUseCase
    {
        public Task<AttendanceScanResponse> ExecuteAsync(ScanAttendanceRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(AttendanceScanResponse.Fail("QR_CODE_INVALID", "کد QR نامعتبر است."));
        }
    }

    private class FakeLeaveLookupService : ILeaveLookupService
    {
        public bool IsOnLeave { get; set; }

        public Task<bool> IsEmployeeOnApprovedLeaveAsync(Guid employeeId, DateTime utcTimestamp, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(IsOnLeave);
        }

        public Task<HashSet<Guid>> GetEmployeeIdsOnApprovedLeaveTodayAsync(Guid organizationId, DateOnly localDate, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new HashSet<Guid>());
        }

        public Task<Dictionary<Guid, ApprovedLeaveInfoDto>> GetEmployeesApprovedLeaveStatusAsync(Guid organizationId, DateTime utcTimestamp, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new Dictionary<Guid, ApprovedLeaveInfoDto>());
        }
    }

    private static AttendanceAuthenticationService CreateAuthenticationService(
        FakeWorkLocationLookupService locationLookup,
        FakeEmployeeLookupService employeeLookup)
    {
        locationLookup.OrganizationId = employeeLookup.OrganizationId;

        return new AttendanceAuthenticationService(
            new FakeOrganizationLookupService { Method = AttendanceMethod.GpsOnly },
            locationLookup,
            Options.Create(new GpsValidationOptions()));
    }

    private static CheckInRequest GpsCheckInRequest() => new()
    {
        Method = "GPS",
        Latitude = CenterLatitude,
        Longitude = CenterLongitude,
        Accuracy = 10
    };

    [Fact]
    public async Task CheckIn_WhenOnApprovedLeave_ThrowsLeaveRestrictionException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new FakeCurrentUserService();
        var empLookup = new FakeEmployeeLookupService();
        var locLookup = new FakeWorkLocationLookupService();
        var leaveLookup = new FakeLeaveLookupService { IsOnLeave = true };

        var useCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            CreateAuthenticationService(locLookup, empLookup),
            leaveLookup);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<LeaveRestrictionException>(() => useCase.ExecuteAsync(GpsCheckInRequest()));
        Assert.Equal("ATTENDANCE_BLOCKED_BY_APPROVED_LEAVE", ex.ErrorCode);
        Assert.Contains("مرخصی", ex.Message);
    }

    [Fact]
    public async Task CheckOut_WhenOnApprovedLeave_ThrowsLeaveRestrictionException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new FakeCurrentUserService();
        var empLookup = new FakeEmployeeLookupService();
        var locLookup = new FakeWorkLocationLookupService();
        var leaveLookup = new FakeLeaveLookupService { IsOnLeave = false };
        var authService = CreateAuthenticationService(locLookup, empLookup);

        var checkInUseCase = new CheckInUseCase(repository, currentUser, empLookup, authService, leaveLookup);
        var checkOutUseCase = new CheckOutUseCase(repository, currentUser, empLookup, authService, leaveLookup);

        // Check in when not on leave
        await checkInUseCase.ExecuteAsync(GpsCheckInRequest());

        // Now employee's leave becomes active
        leaveLookup.IsOnLeave = true;

        // Act & Assert CheckOut
        var ex = await Assert.ThrowsAsync<LeaveRestrictionException>(() => checkOutUseCase.ExecuteAsync(new CheckOutRequest
        {
            Latitude = CenterLatitude,
            Longitude = CenterLongitude,
            Accuracy = 10
        }));
        Assert.Equal("ATTENDANCE_BLOCKED_BY_APPROVED_LEAVE", ex.ErrorCode);
    }

    [Fact]
    public async Task Controller_ReturnsProblemDetailsWithErrorCode_WhenLeaveRestrictionExceptionThrown()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new FakeCurrentUserService();
        var empLookup = new FakeEmployeeLookupService();
        var locLookup = new FakeWorkLocationLookupService();
        var leaveLookup = new FakeLeaveLookupService { IsOnLeave = true };

        var authService = CreateAuthenticationService(locLookup, empLookup);
        var checkInUseCase = new CheckInUseCase(repository, currentUser, empLookup, authService, leaveLookup);
        var checkOutUseCase = new CheckOutUseCase(repository, currentUser, empLookup, authService, leaveLookup);
        var statusUseCase = new GetMyAttendanceStatusUseCase(repository, currentUser, empLookup);
        var historyUseCase = new GetMyAttendanceHistoryUseCase(repository, currentUser, empLookup);
        var orgUseCase = new GetOrganizationAttendanceUseCase(repository, currentUser, empLookup);
        var updateUseCase = new UpdateAttendanceStatusUseCase(repository, currentUser, empLookup);

        var controller = new AttendanceController(
            checkInUseCase,
            checkOutUseCase,
            statusUseCase,
            historyUseCase,
            orgUseCase,
            updateUseCase,
            new FakeScanAttendanceUseCase());

        // Act
        var result = await controller.CheckIn(new CheckInRequest(), CancellationToken.None);

        // Assert
        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
        var problemDetails = Assert.IsType<ProblemDetails>(badRequestResult.Value);

        Assert.Equal(StatusCodes.Status400BadRequest, problemDetails.Status);
        Assert.True(problemDetails.Extensions.ContainsKey("errorCode"));
        Assert.Equal("ATTENDANCE_BLOCKED_BY_APPROVED_LEAVE", problemDetails.Extensions["errorCode"]);
    }
}
