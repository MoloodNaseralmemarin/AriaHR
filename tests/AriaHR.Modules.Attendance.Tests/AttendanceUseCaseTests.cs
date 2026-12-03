using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class AttendanceUseCaseTests
{
    private const double WorkLocationLatitude = 35.6892;
    private const double WorkLocationLongitude = 51.3890;

    private AttendanceDbContext GetInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        return new AttendanceDbContext(options);
    }

    private static CheckInRequest GpsCheckInRequest() => new()
    {
        Method = "GPS",
        Latitude = WorkLocationLatitude,
        Longitude = WorkLocationLongitude,
        Accuracy = 10.0
    };

    private class TestCurrentUserService : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };

        public bool IsInRole(string role) => Roles.Contains(role);

        public Guid ResolveOrganizationId(Guid? requestOrgId)
        {
            if (IsInRole("SystemAdmin"))
            {
                return requestOrgId ?? OrganizationId ?? Guid.Empty;
            }
            return OrganizationId ?? Guid.Empty;
        }
    }

    private class TestEmployeeLookupService : IEmployeeLookupService
    {
        public Guid EmployeeId { get; set; } = Guid.NewGuid();
        public Guid OrganizationId { get; set; } = Guid.NewGuid();
        public string EmployeeFullName { get; set; } = "John Doe";

        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>((EmployeeId, OrganizationId));
        }

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
        {
            var dict = new Dictionary<Guid, (string FirstName, string LastName, string FullName)>
            {
                { EmployeeId, ("John", "Doe", EmployeeFullName) }
            };
            return Task.FromResult<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>>(dict);
        }
    }

    private class TestWorkLocationLookupService : IWorkLocationLookupService
    {
        public bool IsQrValid { get; set; } = true;
        public Guid? QrCodeId { get; set; } = Guid.NewGuid();
        public Guid? WorkLocationId { get; set; } = Guid.NewGuid();
        public string? QrErrorMessage { get; set; }

        public Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(Guid workLocationId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<WorkLocationDetailsDto?>(new WorkLocationDetailsDto(workLocationId, Guid.NewGuid(), "Main Site", 35.6892m, 51.3890m, 200m, true, true, 5));
        }

        public Task<WorkLocationDetailsDto?> GetWorkLocationForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<WorkLocationDetailsDto?>(new WorkLocationDetailsDto(Guid.NewGuid(), organizationId, "Main Site", 35.6892m, 51.3890m, 200m, true, true, 5));
        }

        public Task<QrCodeValidationResultDto> ValidateQrCodeAsync(string qrCodeToken, Guid? expectedOrganizationId = null, DateTime? nowUtc = null, CancellationToken cancellationToken = default)
        {
            if (!IsQrValid)
            {
                return Task.FromResult(new QrCodeValidationResultDto(false, "QR_CODE_INVALID", null, null, null, null, QrErrorMessage ?? "کد QR نامعتبر است."));
            }
            return Task.FromResult(new QrCodeValidationResultDto(true, null, QrCodeId, WorkLocationId, expectedOrganizationId, "Dynamic", null));
        }
    }

    [Fact]
    public async Task CheckIn_Successful_CreatesRecordAndReturnsDto()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService();

        currentUser.OrganizationId = empLookup.OrganizationId;

        var useCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            AttendanceAuthenticationTestFactory.Create(locLookup, AttendanceMethod.GpsOnly));

        var request = GpsCheckInRequest();
        request.Notes = "Check-in test";

        // Act
        var result = await useCase.ExecuteAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(empLookup.EmployeeId, result.EmployeeId);
        Assert.Equal(empLookup.OrganizationId, result.OrganizationId);
        Assert.Equal("Present", result.Status);
        Assert.True(result.IsWithinGeofence);
        Assert.Equal("GPS", result.Method);
        Assert.Null(result.CheckOutTime);

        var dbRecord = await db.AttendanceRecords.FirstOrDefaultAsync(r => r.Id == result.Id);
        Assert.NotNull(dbRecord);
        Assert.Equal("Present", dbRecord.Status);
    }

    [Fact]
    public async Task CheckIn_WhenAlreadyCheckedIn_ThrowsInvalidOperationException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService();

        currentUser.OrganizationId = empLookup.OrganizationId;

        var useCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            AttendanceAuthenticationTestFactory.Create(locLookup, AttendanceMethod.GpsOnly));

        await useCase.ExecuteAsync(GpsCheckInRequest());

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.ExecuteAsync(GpsCheckInRequest()));
        Assert.Contains("ورود فعال", ex.Message);
    }

    [Fact]
    public async Task CheckIn_InvalidQrCode_ThrowsAuthenticationException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService
        {
            IsQrValid = false,
            QrErrorMessage = "کد QR منقضی شده است."
        };

        var useCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            AttendanceAuthenticationTestFactory.Create(locLookup, AttendanceMethod.GpsAndQr));

        var request = new CheckInRequest
        {
            Method = "QRCode",
            QRCodeToken = "invalid_token",
            Latitude = WorkLocationLatitude,
            Longitude = WorkLocationLongitude,
            Accuracy = 5.0
        };

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => useCase.ExecuteAsync(request));
        Assert.Equal("QR_CODE_INVALID", ex.Code);
        Assert.Contains("منقضی", ex.Message);
        Assert.Empty(await db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckOut_Successful_UpdatesRecordWithCheckOutTime()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService();
        var authentication = AttendanceAuthenticationTestFactory.Create(locLookup, AttendanceMethod.GpsOnly);

        var checkInUseCase = new CheckInUseCase(repository, currentUser, empLookup, authentication);
        var checkOutUseCase = new CheckOutUseCase(repository, currentUser, empLookup, authentication);

        await checkInUseCase.ExecuteAsync(GpsCheckInRequest());

        var checkOutRequest = new CheckOutRequest
        {
            Latitude = 35.6895,
            Longitude = 51.3892,
            Accuracy = 8.0,
            Notes = "Finished work day"
        };

        // Act
        var result = await checkOutUseCase.ExecuteAsync(checkOutRequest);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.CheckOutTime);
        Assert.Equal("Completed", result.Status);
        Assert.Equal(35.6895, result.CheckOutLatitude);

        var active = await repository.GetActiveCheckInByEmployeeIdAsync(empLookup.EmployeeId);
        Assert.Null(active);
    }

    [Fact]
    public async Task CheckOut_WithoutActiveCheckIn_ThrowsInvalidOperationException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService();

        var checkOutUseCase = new CheckOutUseCase(
            repository,
            currentUser,
            empLookup,
            AttendanceAuthenticationTestFactory.Create(locLookup, AttendanceMethod.GpsAndQr));

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => checkOutUseCase.ExecuteAsync(new CheckOutRequest()));
        Assert.Contains("خروج یافت نشد", ex.Message);
    }

    [Fact]
    public async Task GetMyStatus_ReturnsActiveCheckInOrNull()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService();

        var checkInUseCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            AttendanceAuthenticationTestFactory.Create(locLookup, AttendanceMethod.GpsOnly));
        var statusUseCase = new GetMyAttendanceStatusUseCase(repository, currentUser, empLookup);

        // Initial status should be null
        var initial = await statusUseCase.ExecuteAsync();
        Assert.Null(initial);

        // Check in
        await checkInUseCase.ExecuteAsync(GpsCheckInRequest());

        // Status should return active check-in
        var active = await statusUseCase.ExecuteAsync();
        Assert.NotNull(active);
        Assert.Equal(empLookup.EmployeeId, active.EmployeeId);
    }

    [Fact]
    public async Task GetOrganizationAttendance_CenterManager_MismatchedOrgId_ThrowsUnauthorized()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService
        {
            Roles = new List<string> { "CenterManager" },
            OrganizationId = Guid.NewGuid()
        };
        var empLookup = new TestEmployeeLookupService();

        var orgUseCase = new GetOrganizationAttendanceUseCase(repository, currentUser, empLookup);

        // Act & Assert
        var otherOrgId = Guid.NewGuid();
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            orgUseCase.ExecuteAsync(organizationId: otherOrgId));

        Assert.Contains("عدم دسترسی", ex.Message);
    }

    [Fact]
    public async Task UpdateAttendanceStatus_CenterManager_UpdatesStatusAndApprovalInfo()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService
        {
            Roles = new List<string> { "CenterManager" },
            OrganizationId = Guid.NewGuid()
        };
        var empLookup = new TestEmployeeLookupService { OrganizationId = currentUser.OrganizationId.Value };

        var record = new Domain.Entities.AttendanceRecord
        {
            Id = Guid.NewGuid(),
            OrganizationId = currentUser.OrganizationId.Value,
            EmployeeId = empLookup.EmployeeId,
            CheckInTime = DateTime.UtcNow,
            Method = "Manual",
            Status = "Pending"
        };
        db.AttendanceRecords.Add(record);
        await db.SaveChangesAsync();

        var useCase = new UpdateAttendanceStatusUseCase(repository, currentUser, empLookup);
        var updateReq = new UpdateAttendanceStatusRequest
        {
            Status = "Approved",
            Notes = "Verified by manager"
        };

        // Act
        var result = await useCase.ExecuteAsync(record.Id, updateReq);

        // Assert
        Assert.Equal("Approved", result.Status);
        Assert.Equal(currentUser.UserId, result.ApprovedBy);
        Assert.NotNull(result.ApprovedAt);
    }
}
