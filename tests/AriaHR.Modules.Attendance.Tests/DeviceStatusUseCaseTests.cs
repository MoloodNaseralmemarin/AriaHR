using AriaHR.Modules.Attendance.Application.UseCases;
using AriaHR.Shared.Services;
using Xunit;

namespace AriaHR.Modules.Attendance.Tests;

public class DeviceStatusUseCaseTests
{
    private class TestCurrentUserService : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId) => OrganizationId ?? Guid.Empty;
    }

    private class TestEmployeeLookupService : IEmployeeLookupService
    {
        public Guid EmployeeId { get; set; } = Guid.NewGuid();
        public Guid OrganizationId { get; set; } = Guid.NewGuid();
        public bool HasEmployee { get; set; } = true;

        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            if (!HasEmployee) return Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>(null);
            return Task.FromResult<(Guid EmployeeId, Guid OrganizationId)?>((EmployeeId, OrganizationId));
        }

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>>(new Dictionary<Guid, (string, string, string)>());
    }

    private class FakeStatusService : ITrustedDeviceStatusService
    {
        public TrustedDeviceStatus Status { get; set; } = new TrustedDeviceStatus(ApprovalStatus: "Unknown", StatusMessage: "هیچ دستگاه ثبت‌شده‌ای یافت نشد.");
        public Task<TrustedDeviceStatus> GetStatusAsync(Guid userId, Guid employeeId, Guid organizationId, CancellationToken cancellationToken = default)
            => Task.FromResult(Status);
    }

    private static GetMyDeviceStatusUseCase CreateUseCase(
        ITrustedDeviceStatusService? statusService = null,
        TestCurrentUserService? currentUser = null,
        TestEmployeeLookupService? empLookup = null)
    {
        return new GetMyDeviceStatusUseCase(
            currentUser ?? new TestCurrentUserService(),
            empLookup ?? new TestEmployeeLookupService(),
            statusService ?? new FakeStatusService());
    }

    [Fact]
    public async Task GetDeviceStatus_Unauthenticated_ThrowsUnauthorized()
    {
        var useCase = CreateUseCase(currentUser: new TestCurrentUserService { UserId = Guid.Empty });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.ExecuteAsync());
    }

    [Fact]
    public async Task GetDeviceStatus_MissingEmployee_ThrowsUnauthorized()
    {
        var useCase = CreateUseCase(empLookup: new TestEmployeeLookupService { HasEmployee = false });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.ExecuteAsync());
    }

    [Fact]
    public async Task GetDeviceStatus_NoRegisteredDevice_ReturnsUnknownStatus()
    {
        var useCase = CreateUseCase();

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Unknown", result.ApprovalStatus);
        Assert.False(result.IsAttendanceAllowed);
        Assert.False(result.IsCurrentDeviceTrusted);
    }

    [Fact]
    public async Task GetDeviceStatus_AuthorizedDevice_ReturnsApprovedContractFields()
    {
        var deviceId = Guid.NewGuid();
        var registeredAt = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        var statusService = new FakeStatusService
        {
            Status = new TrustedDeviceStatus(
                DeviceId: deviceId,
                DeviceName: "Galaxy S24",
                DeviceType: "Android",
                IsCurrentDeviceTrusted: true,
                ApprovalStatus: "Approved",
                IsAttendanceAllowed: true,
                RegistrationDateUtc: registeredAt,
                ApprovalDateUtc: registeredAt,
                StatusMessage: "دستگاه جاری تأیید شده است.")
        };
        var useCase = CreateUseCase(statusService);

        var result = await useCase.ExecuteAsync();

        Assert.Equal(deviceId, result.DeviceId);
        Assert.Equal("Galaxy S24", result.DeviceName);
        Assert.Equal("Android", result.DeviceType);
        Assert.Equal("Approved", result.ApprovalStatus);
        Assert.True(result.IsCurrentDeviceTrusted);
        Assert.True(result.IsAttendanceAllowed);
        Assert.Equal(registeredAt, result.RegistrationDate);
        Assert.Equal(registeredAt, result.ApprovalDate);
    }

    [Fact]
    public async Task GetDeviceStatus_UnauthorizedDevice_IsNotTrustedAndNotAllowed()
    {
        var statusService = new FakeStatusService
        {
            Status = new TrustedDeviceStatus(
                ApprovalStatus: "Unknown",
                IsCurrentDeviceTrusted: false,
                IsAttendanceAllowed: false,
                StatusMessage: "دستگاه جاری تأیید نشده است.")
        };
        var useCase = CreateUseCase(statusService);

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Unknown", result.ApprovalStatus);
        Assert.False(result.IsCurrentDeviceTrusted);
        Assert.False(result.IsAttendanceAllowed);
    }

    [Fact]
    public async Task GetDeviceStatus_RevokedDevice_ReturnsRevokedAndNotAllowed()
    {
        var statusService = new FakeStatusService
        {
            Status = new TrustedDeviceStatus(
                ApprovalStatus: "Revoked",
                IsCurrentDeviceTrusted: false,
                IsAttendanceAllowed: false,
                RejectionReason: "Revoked by admin")
        };
        var useCase = CreateUseCase(statusService);

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Revoked", result.ApprovalStatus);
        Assert.False(result.IsAttendanceAllowed);
        Assert.Equal("Revoked by admin", result.RejectionReason);
    }

    [Fact]
    public async Task GetDeviceStatus_PendingDevice_ReturnsPendingAndNotAllowed()
    {
        var statusService = new FakeStatusService
        {
            Status = new TrustedDeviceStatus(
                ApprovalStatus: "Pending",
                IsCurrentDeviceTrusted: false,
                IsAttendanceAllowed: false,
                PendingRequestStatus: "Pending")
        };
        var useCase = CreateUseCase(statusService);

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Pending", result.ApprovalStatus);
        Assert.Equal("Pending", result.PendingRequestStatus);
        Assert.False(result.IsAttendanceAllowed);
    }

    [Fact]
    public async Task GetDeviceStatus_PendingDeviceReplacement_ReportsPendingRequest()
    {
        var statusService = new FakeStatusService
        {
            Status = new TrustedDeviceStatus(
                DeviceName: "Old Phone",
                IsCurrentDeviceTrusted: true,
                ApprovalStatus: "Approved",
                IsAttendanceAllowed: true,
                PendingRequestStatus: "Pending")
        };
        var useCase = CreateUseCase(statusService);

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Approved", result.ApprovalStatus);
        Assert.Equal("Pending", result.PendingRequestStatus);
        Assert.True(result.IsAttendanceAllowed);
    }

    [Fact]
    public async Task GetDeviceStatus_ApprovedReplacement_ReturnsNewDeviceApproved()
    {
        var statusService = new FakeStatusService
        {
            Status = new TrustedDeviceStatus(
                DeviceId: Guid.NewGuid(),
                DeviceName: "New Phone",
                IsCurrentDeviceTrusted: true,
                ApprovalStatus: "Approved",
                IsAttendanceAllowed: true,
                PendingRequestStatus: null)
        };
        var useCase = CreateUseCase(statusService);

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Approved", result.ApprovalStatus);
        Assert.Equal("New Phone", result.DeviceName);
        Assert.Null(result.PendingRequestStatus);
        Assert.True(result.IsAttendanceAllowed);
    }

    [Fact]
    public async Task GetDeviceStatus_ServiceUnavailable_ReturnsUnknown()
    {
        var useCase = CreateUseCase(statusService: null!);
        useCase = new GetMyDeviceStatusUseCase(
            new TestCurrentUserService(),
            new TestEmployeeLookupService(),
            null);

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Unknown", result.ApprovalStatus);
        Assert.False(result.IsAttendanceAllowed);
    }
}
