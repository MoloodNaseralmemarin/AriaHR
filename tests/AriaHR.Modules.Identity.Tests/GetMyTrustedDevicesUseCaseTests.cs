using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Application.UseCases;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Shared.Services;

using TrustedDevice = AriaHR.Modules.Identity.Domain.Entities.TrustedDevice;
using Xunit;

namespace AriaHR.Modules.Identity.Tests;

public class GetMyTrustedDevicesUseCaseTests
{
    private sealed class TestCurrentUserService : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; } = Guid.NewGuid();
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId) => OrganizationId ?? Guid.Empty;
    }

    private sealed class TestEmployeeLookupService : IEmployeeLookupService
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

    private sealed class FakeRepository : ITrustedDeviceRepository
    {
        public List<TrustedDevice> Devices { get; } = new();
        public Guid? LastOrganizationId { get; private set; }
        public Guid? LastEmployeeId { get; private set; }

        public Task<TrustedDevice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Devices.FirstOrDefault(d => d.Id == id));

        public Task<TrustedDevice?> GetActiveByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
            => Task.FromResult(Devices.FirstOrDefault(d => d.OrganizationId == organizationId && d.EmployeeId == employeeId && d.Status == "Active" && !d.IsDeleted));

        public Task<TrustedDevice?> GetByThumbprintAsync(string publicKeyThumbprint, CancellationToken cancellationToken = default)
            => Task.FromResult<TrustedDevice?>(null);

        public Task<IReadOnlyList<TrustedDevice>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<TrustedDevice>>(Devices.Where(d => d.UserId == userId).ToList());

        public Task<IReadOnlyList<TrustedDevice>> GetByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
        {
            LastOrganizationId = organizationId;
            LastEmployeeId = employeeId;
            return Task.FromResult<IReadOnlyList<TrustedDevice>>(Devices.Where(d => d.OrganizationId == organizationId && d.EmployeeId == employeeId && !d.IsDeleted).ToList());
        }

        public Task AddAsync(TrustedDevice device, CancellationToken cancellationToken = default)
        {
            Devices.Add(device);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(TrustedDevice device, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void ClearChanges() { }
    }

    private static TrustedDevice MakeDevice(Guid orgId, Guid employeeId, Guid userId, string status, DateTime createdAt, string? name = "Phone")
    {
        return new TrustedDevice
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = employeeId,
            UserId = userId,
            Platform = "Android",
            OsVersion = "14",
            DeviceName = name,
            PublicKey = "public-key",
            KeyAlgorithm = "RS256",
            PublicKeyThumbprint = Guid.NewGuid().ToString("N"),
            Status = status,
            CreatedAtUtc = createdAt,
            ActivatedAtUtc = status == "Active" ? createdAt : null,
            LastSeenAtUtc = createdAt.AddHours(1),
            RevokedAtUtc = status == "Revoked" ? createdAt.AddDays(1) : null,
            RevocationReason = status == "Revoked" ? "Revoked by admin" : null
        };
    }

    private static GetMyTrustedDevicesUseCase CreateUseCase(
        TestCurrentUserService? currentUser = null,
        TestEmployeeLookupService? empLookup = null,
        FakeRepository? repository = null)
    {
        var user = currentUser ?? new TestCurrentUserService();
        var lookup = empLookup ?? new TestEmployeeLookupService();
        var repo = repository ?? new FakeRepository();
        if (empLookup != null)
        {
            repo = repository ?? new FakeRepository();
        }
        return new GetMyTrustedDevicesUseCase(user, lookup, repo);
    }

    [Fact]
    public async Task GetMyDevices_Unauthenticated_ThrowsUnauthorized()
    {
        var useCase = new GetMyTrustedDevicesUseCase(
            new TestCurrentUserService { UserId = Guid.Empty },
            new TestEmployeeLookupService(),
            new FakeRepository());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.ExecuteAsync());
    }

    [Fact]
    public async Task GetMyDevices_MissingEmployee_ThrowsUnauthorized()
    {
        var useCase = new GetMyTrustedDevicesUseCase(
            new TestCurrentUserService(),
            new TestEmployeeLookupService { HasEmployee = false },
            new FakeRepository());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => useCase.ExecuteAsync());
    }

    [Fact]
    public async Task GetMyDevices_ReturnsOnlyCurrentEmployeeDevices()
    {
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService
        {
            EmployeeId = Guid.NewGuid(),
            OrganizationId = Guid.NewGuid()
        };
        currentUser.OrganizationId = empLookup.OrganizationId;

        var otherEmployeeId = Guid.NewGuid();
        var repository = new FakeRepository();
        repository.Devices.Add(MakeDevice(empLookup.OrganizationId, empLookup.EmployeeId, currentUser.UserId, "Active", DateTime.UtcNow, "My Phone"));
        repository.Devices.Add(MakeDevice(empLookup.OrganizationId, otherEmployeeId, Guid.NewGuid(), "Active", DateTime.UtcNow, "Other Phone"));

        var useCase = new GetMyTrustedDevicesUseCase(currentUser, empLookup, repository);
        var result = await useCase.ExecuteAsync();

        Assert.Single(result.Devices);
        Assert.Equal("My Phone", result.Devices[0].DeviceName);
        Assert.Equal(empLookup.EmployeeId, repository.LastEmployeeId);
        Assert.Equal(empLookup.OrganizationId, repository.LastOrganizationId);
    }

    [Fact]
    public async Task GetMyDevices_IdentifiesCurrentActiveDevice()
    {
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        currentUser.OrganizationId = empLookup.OrganizationId;

        var repository = new FakeRepository();
        var active = MakeDevice(empLookup.OrganizationId, empLookup.EmployeeId, currentUser.UserId, "Active", DateTime.UtcNow, "Active Phone");
        var revoked = MakeDevice(empLookup.OrganizationId, empLookup.EmployeeId, currentUser.UserId, "Revoked", DateTime.UtcNow.AddDays(-1), "Revoked Phone");
        repository.Devices.Add(active);
        repository.Devices.Add(revoked);

        var useCase = new GetMyTrustedDevicesUseCase(currentUser, empLookup, repository);
        var result = await useCase.ExecuteAsync();

        Assert.Equal(active.Id, result.CurrentDevice?.DeviceId);
        Assert.True(result.Devices.First(d => d.DeviceId == active.Id).IsCurrentDevice);
        Assert.False(result.Devices.First(d => d.DeviceId == revoked.Id).IsCurrentDevice);
    }

    [Fact]
    public async Task GetMyDevices_GroupsActivePendingAndRevoked()
    {
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        currentUser.OrganizationId = empLookup.OrganizationId;

        var repository = new FakeRepository();
        repository.Devices.Add(MakeDevice(empLookup.OrganizationId, empLookup.EmployeeId, currentUser.UserId, "Active", DateTime.UtcNow, "Active Phone"));
        repository.Devices.Add(MakeDevice(empLookup.OrganizationId, empLookup.EmployeeId, currentUser.UserId, "Pending", DateTime.UtcNow, "Pending Phone"));
        repository.Devices.Add(MakeDevice(empLookup.OrganizationId, empLookup.EmployeeId, currentUser.UserId, "Revoked", DateTime.UtcNow, "Revoked Phone"));

        var useCase = new GetMyTrustedDevicesUseCase(currentUser, empLookup, repository);
        var result = await useCase.ExecuteAsync();

        Assert.NotNull(result.CurrentDevice);
        Assert.Single(result.PendingDevices);
        Assert.Single(result.RevokedDevices);
        Assert.Equal("Pending", result.PendingDevices[0].ApprovalStatus);
        Assert.Equal("Revoked", result.RevokedDevices[0].ApprovalStatus);
    }

    [Fact]
    public async Task GetMyDevices_DoesNotExposeSensitiveInformation()
    {
        var currentUser = new TestCurrentUserService();
        var empLookup = new TestEmployeeLookupService();
        currentUser.OrganizationId = empLookup.OrganizationId;

        var repository = new FakeRepository();
        repository.Devices.Add(MakeDevice(empLookup.OrganizationId, empLookup.EmployeeId, currentUser.UserId, "Active", DateTime.UtcNow, "Active Phone"));

        var useCase = new GetMyTrustedDevicesUseCase(currentUser, empLookup, repository);
        var result = await useCase.ExecuteAsync();

        var json = System.Text.Json.JsonSerializer.Serialize(result.Devices);
        Assert.DoesNotContain("PublicKey", json);
        Assert.DoesNotContain("Thumbprint", json);
        Assert.DoesNotContain("DeviceIdentifierHash", json);
        Assert.DoesNotContain("Token", json);
    }
}
