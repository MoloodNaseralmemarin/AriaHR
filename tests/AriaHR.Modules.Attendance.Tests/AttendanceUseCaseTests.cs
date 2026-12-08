using AriaHR.Modules.Attendance.API.Controllers;
using AriaHR.Modules.Attendance.Application;
using AriaHR.Modules.Attendance.Application.Authentication;
using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.Exceptions;
using AriaHR.Modules.Attendance.Application.Options;
using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Modules.Attendance.Infrastructure.Persistence;
using AriaHR.Modules.Attendance.Infrastructure.Repositories;
using AriaHR.Shared.Enums;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class AttendanceUseCaseTests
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

    private class TestOrganizationLookupService : IOrganizationLookupService
    {
        public AttendanceMethod Method { get; set; } = AttendanceMethod.GpsOnly;

        public Task<string?> GetOrganizationNameByIdAsync(Guid organizationId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>("Test Center");

        public Task<AttendanceMethod> GetAttendanceMethodAsync(Guid organizationId, CancellationToken cancellationToken = default)
            => Task.FromResult(Method);
    }

    private class TestWorkLocationLookupService : IWorkLocationLookupService
    {
        public bool IsQrValid { get; set; } = true;
        public Guid? QrCodeId { get; set; } = Guid.NewGuid();
        public Guid? WorkLocationId { get; set; } = Guid.NewGuid();
        public Guid OrganizationId { get; set; } = Guid.NewGuid();
        public string? QrErrorMessage { get; set; }
        public decimal AllowedRadius { get; set; } = 200m;
        public bool IsActive { get; set; } = true;
        public AttendanceMethod VerificationMode { get; set; } = AttendanceMethod.GpsOnly;

        public Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(Guid workLocationId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<WorkLocationDetailsDto?>(new WorkLocationDetailsDto(
                workLocationId,
                OrganizationId,
                "Main Site",
                (decimal)CenterLatitude,
                (decimal)CenterLongitude,
                AllowedRadius,
                IsActive,
                VerificationMode == AttendanceMethod.GpsAndQr,
                5,
                VerificationMode));
        }

        public Task<WorkLocationDetailsDto?> GetWorkLocationForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
        {
            return GetWorkLocationByIdAsync(WorkLocationId ?? Guid.NewGuid(), cancellationToken);
        }

        public Task<IReadOnlyList<WorkLocationDetailsDto>> GetActiveWorkLocationsForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default)
        {
            if (!IsActive)
            {
                return Task.FromResult<IReadOnlyList<WorkLocationDetailsDto>>(Array.Empty<WorkLocationDetailsDto>());
            }

            return Task.FromResult<IReadOnlyList<WorkLocationDetailsDto>>(new List<WorkLocationDetailsDto>
            {
                new(
                    WorkLocationId ?? Guid.NewGuid(),
                    OrganizationId,
                    "Main Site",
                    (decimal)CenterLatitude,
                    (decimal)CenterLongitude,
                    AllowedRadius,
                    true,
                    VerificationMode == AttendanceMethod.GpsAndQr,
                    5,
                    VerificationMode)
            });
        }

        public Task<QrCodeValidationResultDto> ValidateQrCodeAsync(string qrCodeToken, Guid? expectedOrganizationId = null, DateTime? nowUtc = null, CancellationToken cancellationToken = default)
        {
            if (!IsQrValid)
            {
                return Task.FromResult(new QrCodeValidationResultDto(false, AttendanceErrorCodes.QrCodeInvalid, null, null, null, null, QrErrorMessage ?? "کد QR نامعتبر است."));
            }
            return Task.FromResult(new QrCodeValidationResultDto(true, null, QrCodeId, WorkLocationId, OrganizationId, "Dynamic", null));
        }
    }

    private static AttendanceAuthenticationService CreateAuthenticationService(
        TestWorkLocationLookupService locationLookup,
        AttendanceMethod method = AttendanceMethod.GpsOnly)
    {
        locationLookup.VerificationMode = method == AttendanceMethod.GpsAndQr
            ? AttendanceMethod.GpsAndQr
            : AttendanceMethod.GpsOnly;

        return new AttendanceAuthenticationService(
            locationLookup,
            Options.Create(new GpsValidationOptions()));
    }

    private static CheckInRequest GpsCheckInRequest() => new()
    {
        Method = "GPS",
        Latitude = CenterLatitude,
        Longitude = CenterLongitude,
        Accuracy = 10.0,
        Notes = "Check-in test"
    };

    [Fact]
    public async Task CheckIn_GpsOnlyCenter_WithoutQrCode_RegistersAttendance()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        currentUser.OrganizationId = empLookup.OrganizationId;

        var useCase = new CheckInUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup));
        var request = GpsCheckInRequest();

        // Act
        var result = await useCase.ExecuteAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(empLookup.EmployeeId, result.EmployeeId);
        Assert.Equal(empLookup.OrganizationId, result.OrganizationId);
        Assert.Equal("Present", result.Status);
        Assert.True(result.IsWithinGeofence);
        Assert.Equal("GPS", result.Method);
        Assert.Null(result.QRCodeId);
        Assert.Null(result.CheckOutTime);
        Assert.NotNull(result.CheckInDistanceInMeters);

        var dbRecord = await db.AttendanceRecords.FirstOrDefaultAsync(r => r.Id == result.Id);
        Assert.NotNull(dbRecord);
        Assert.Equal("Present", dbRecord.Status);
    }

    [Fact]
    public async Task CheckIn_GpsAndQrCenter_WithoutQrCode_IsRejected()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        var useCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            CreateAuthenticationService(locLookup, AttendanceMethod.GpsAndQr));

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => useCase.ExecuteAsync(GpsCheckInRequest()));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);
        Assert.Empty(await db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckIn_GpsAndQrCenter_WithGpsAndQrCode_RegistersAttendance()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        var useCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            CreateAuthenticationService(locLookup, AttendanceMethod.GpsAndQr));

        var request = GpsCheckInRequest();
        request.QRCodeToken = "valid-token";

        var result = await useCase.ExecuteAsync(request);

        Assert.Equal("QRCode", result.Method);
        Assert.NotNull(result.QRCodeId);
        Assert.True(result.IsWithinGeofence);
    }

    [Fact]
    public async Task CheckIn_GpsOnlyCenter_WithQrCode_IsRejected()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        var useCase = new CheckInUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup));

        var request = GpsCheckInRequest();
        request.QRCodeToken = "valid-token";

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => useCase.ExecuteAsync(request));

        Assert.Equal(AttendanceErrorCodes.QrCodeNotAllowed, ex.Code);
        Assert.Empty(await db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckIn_WithoutGpsData_IsRejectedEvenWhenTheClientClaimsGpsMethod()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        var useCase = new CheckInUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup));

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            useCase.ExecuteAsync(new CheckInRequest { Method = "GPS" }));

        Assert.Equal(AttendanceErrorCodes.LocationUnavailable, ex.Code);
        Assert.Empty(await db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckIn_OutsideAllowedRadius_IsRejected()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId, AllowedRadius = 5m };

        var useCase = new CheckInUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup));

        var request = GpsCheckInRequest();
        request.Latitude = CenterLatitude + 0.01; // roughly 1.1 km away

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => useCase.ExecuteAsync(request));

        Assert.Equal(AttendanceErrorCodes.OutsideAllowedRadius, ex.Code);
        Assert.Empty(await db.AttendanceRecords.ToListAsync());
    }

    [Fact]
    public async Task CheckIn_WhenAlreadyCheckedIn_ThrowsInvalidOperationException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        currentUser.OrganizationId = empLookup.OrganizationId;

        var useCase = new CheckInUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup));

        await useCase.ExecuteAsync(GpsCheckInRequest());

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.ExecuteAsync(GpsCheckInRequest()));
        Assert.Contains("ورود فعال", ex.Message);
    }

    [Fact]
    public async Task CheckIn_InvalidQrCode_ThrowsAttendanceScanException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService
        {
            OrganizationId = empLookup.OrganizationId,
            IsQrValid = false,
            QrErrorMessage = "کد QR منقضی شده است."
        };

        var useCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            CreateAuthenticationService(locLookup, AttendanceMethod.GpsAndQr));

        var request = GpsCheckInRequest();
        request.Method = "QRCode";
        request.QRCodeToken = "invalid_token";

        // Act & Assert
        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => useCase.ExecuteAsync(request));
        Assert.Equal(AttendanceErrorCodes.QrCodeInvalid, ex.Code);
        Assert.Contains("منقضی", ex.Message);
    }

    [Fact]
    public async Task CheckOut_Successful_UpdatesRecordWithCheckOutTime()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };
        var authService = CreateAuthenticationService(locLookup);

        var checkInUseCase = new CheckInUseCase(repository, currentUser, empLookup, authService);
        var checkOutUseCase = new CheckOutUseCase(repository, currentUser, empLookup, authService);

        await checkInUseCase.ExecuteAsync(GpsCheckInRequest());

        var checkOutRequest = new CheckOutRequest
        {
            Latitude = CenterLatitude,
            Longitude = CenterLongitude,
            Accuracy = 8,
            Notes = "Finished work day"
        };

        // Act
        var result = await checkOutUseCase.ExecuteAsync(checkOutRequest);

        // Assert
        Assert.NotNull(result);
        Assert.NotNull(result.CheckOutTime);
        Assert.Equal("Completed", result.Status);
        Assert.Equal(CenterLatitude, result.CheckOutLatitude);
        Assert.NotNull(result.CheckOutDistanceInMeters);
        Assert.NotNull(result.CheckOutLocationTimestampUtc);

        var active = await repository.GetActiveCheckInByEmployeeIdAsync(empLookup.EmployeeId);
        Assert.Null(active);
    }

    [Fact]
    public async Task CheckOut_WithoutGpsData_IsRejected()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };
        var authService = CreateAuthenticationService(locLookup);

        var checkInUseCase = new CheckInUseCase(repository, currentUser, empLookup, authService);
        var checkOutUseCase = new CheckOutUseCase(repository, currentUser, empLookup, authService);

        await checkInUseCase.ExecuteAsync(GpsCheckInRequest());

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() =>
            checkOutUseCase.ExecuteAsync(new CheckOutRequest()));

        Assert.Equal(AttendanceErrorCodes.LocationUnavailable, ex.Code);

        var active = await repository.GetActiveCheckInByEmployeeIdAsync(empLookup.EmployeeId);
        Assert.NotNull(active);
    }

    [Fact]
    public async Task CheckOut_GpsAndQrCenter_WithoutQrCode_IsRejected()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };
        var authService = CreateAuthenticationService(locLookup, AttendanceMethod.GpsAndQr);

        var checkInUseCase = new CheckInUseCase(repository, currentUser, empLookup, authService);
        var checkOutUseCase = new CheckOutUseCase(repository, currentUser, empLookup, authService);

        var checkInRequest = GpsCheckInRequest();
        checkInRequest.QRCodeToken = "valid-token";
        await checkInUseCase.ExecuteAsync(checkInRequest);

        var ex = await Assert.ThrowsAsync<AttendanceScanException>(() => checkOutUseCase.ExecuteAsync(new CheckOutRequest
        {
            Latitude = CenterLatitude,
            Longitude = CenterLongitude,
            Accuracy = 8
        }));

        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, ex.Code);

        var active = await repository.GetActiveCheckInByEmployeeIdAsync(empLookup.EmployeeId);
        Assert.NotNull(active);
    }

    [Fact]
    public async Task CheckOut_WithoutActiveCheckIn_ThrowsInvalidOperationException()
    {
        // Arrange
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        var checkOutUseCase = new CheckOutUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup));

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
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        var checkInUseCase = new CheckInUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup));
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

    [Fact]
    public async Task GetMyAttendanceAuthenticationConfig_ReflectsTheConfiguredCenterMethod()
    {
        using var db = GetInMemoryDbContext();
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService
        {
            OrganizationId = empLookup.OrganizationId,
            VerificationMode = AttendanceMethod.GpsAndQr
        };
        var orgLookup = new TestOrganizationLookupService { Method = AttendanceMethod.GpsAndQr };

        var useCase = new GetMyAttendanceAuthenticationConfigUseCase(
            currentUser,
            empLookup,
            orgLookup,
            locLookup,
            Options.Create(new GpsValidationOptions { MaxGpsAccuracyInMeters = 100 }));

        var qrConfig = await useCase.ExecuteAsync();

        Assert.Equal(AttendanceMethod.GpsAndQr, qrConfig.AttendanceMethod);
        Assert.True(qrConfig.QrCodeRequired);
        Assert.True(qrConfig.GpsRequired);
        Assert.Equal(100, qrConfig.MaxGpsAccuracyInMeters);
        Assert.NotNull(qrConfig.WorkLocationId);
        Assert.Equal(empLookup.OrganizationId, qrConfig.OrganizationId);

        // A change of the work location configuration must be visible immediately.
        locLookup.VerificationMode = AttendanceMethod.GpsOnly;

        var gpsConfig = await useCase.ExecuteAsync();

        Assert.Equal(AttendanceMethod.GpsOnly, gpsConfig.AttendanceMethod);
        Assert.False(gpsConfig.QrCodeRequired);
    }

    [Fact]
    public async Task Controller_CheckInWithoutQrForGpsAndQrCenter_Returns400WithStableErrorCode()
    {
        using var db = GetInMemoryDbContext();
        var repository = new AttendanceRecordRepository(db);
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var locLookup = new TestWorkLocationLookupService { OrganizationId = empLookup.OrganizationId };

        var checkInUseCase = new CheckInUseCase(
            repository,
            currentUser,
            empLookup,
            CreateAuthenticationService(locLookup, AttendanceMethod.GpsAndQr));

        var controller = new AttendanceController(
            checkInUseCase,
            new CheckOutUseCase(repository, currentUser, empLookup, CreateAuthenticationService(locLookup, AttendanceMethod.GpsAndQr)),
            new GetMyAttendanceStatusUseCase(repository, currentUser, empLookup),
            new GetMyAttendanceHistoryUseCase(repository, currentUser, empLookup),
            new GetOrganizationAttendanceUseCase(repository, currentUser, empLookup),
            new UpdateAttendanceStatusUseCase(repository, currentUser, empLookup),
            new FakeScanAttendanceUseCase());

        var result = await controller.CheckIn(GpsCheckInRequest(), CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(400, objectResult.StatusCode);

        var problem = Assert.IsType<ProblemDetails>(objectResult.Value);
        Assert.Equal(AttendanceErrorCodes.QrCodeRequired, problem.Extensions["errorCode"]);
        Assert.Empty(await db.AttendanceRecords.ToListAsync());
    }

    private sealed class FakeScanAttendanceUseCase : IScanAttendanceUseCase
    {
        public Task<AttendanceScanResponse> ExecuteAsync(ScanAttendanceRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(AttendanceScanResponse.Fail(AttendanceErrorCodes.QrCodeInvalid, "کد نامعتبر"));
    }
}
