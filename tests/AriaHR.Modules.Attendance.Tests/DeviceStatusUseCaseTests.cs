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

    [Fact]
    public async Task GetDeviceStatus_Unauthenticated_ThrowsUnauthorized()
    {
        var currentUser = new TestCurrentUserService { UserId = Guid.Empty };
        var empLookup = new TestEmployeeLookupService();
        var useCase = new GetMyDeviceStatusUseCase(currentUser, empLookup, new FakeStatusService());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.ExecuteAsync());
    }

    [Fact]
    public async Task GetDeviceStatus_MissingEmployee_ThrowsUnauthorized()
    {
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService { HasEmployee = false };
        var useCase = new GetMyDeviceStatusUseCase(currentUser, empLookup, new FakeStatusService());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.ExecuteAsync());
    }

    [Fact]
    public async Task GetDeviceStatus_NoRegisteredDevice_ReturnsUnknownStatus()
    {
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var useCase = new GetMyDeviceStatusUseCase(currentUser, empLookup, new FakeStatusService());

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Unknown", result.ApprovalStatus);
        Assert.False(result.IsAttendanceAllowed);
    }

    [Fact]
    public async Task GetDeviceStatus_ServiceUnavailable_ReturnsUnknown()
    {
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        var useCase = new GetMyDeviceStatusUseCase(currentUser, empLookup, null);

        var result = await useCase.ExecuteAsync();

        Assert.Equal("Unknown", result.ApprovalStatus);
    }
}
