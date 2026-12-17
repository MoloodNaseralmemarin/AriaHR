using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

/// <summary>
/// Concurrency tests run on SQLite (relational) so real transactions and
/// filtered unique indexes are enforced. InMemory does not enforce either.
/// </summary>
public class DeviceReplacementConcurrencyTests
{
    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; }
        public Guid? OrganizationId { get; set; }
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId = null) => OrganizationId ?? Guid.Empty;
    }

    private sealed class FakeEmployeeLookup : IEmployeeLookupService
    {
        public Guid EmployeeId { get; set; }
        public Guid OrganizationId { get; set; }

        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(
            Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid, Guid)?>((EmployeeId, OrganizationId));

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(
            IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string, string, string)>>(
                new Dictionary<Guid, (string, string, string)>());
    }

    private sealed class SqliteDatabase : IDisposable
    {
        public string ConnectionString { get; }
        private readonly SqliteConnection _keepAlive;

        public SqliteDatabase()
        {
            ConnectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"file:{Guid.NewGuid():N}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared,
                ForeignKeys = false
            }.ToString();
            _keepAlive = new SqliteConnection(ConnectionString);
            _keepAlive.Open();

            using var context = CreateContext();
            context.Database.EnsureCreated();
        }

        public OrganizationDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<OrganizationDbContext>()
                .UseSqlite(ConnectionString)
                .Options;
            return new OrganizationDbContext(options);
        }

        public void Dispose()
        {
            _keepAlive.Dispose();
            SqliteConnection.ClearAllPools();
        }
    }

    private static async Task<(Guid EmployeeId, Guid OrganizationId, Guid RequestId)> SeedPendingRequestAsync(SqliteDatabase db)
    {
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var managerId = Guid.NewGuid();

        using var context = db.CreateContext();
        var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
        await deviceService.RegisterDeviceAsync(employeeId, "device-A");

        var requestRepo = new DeviceReplacementRequestRepository(context);
        var submit = new SubmitDeviceReplacementRequest(
            requestRepo,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = Guid.NewGuid(), OrganizationId = orgId, Roles = new List<string> { "Employee" } });

        var pending = await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید"
        });

        return (employeeId, orgId, pending.Id);
    }

    [Fact]
    public async Task ConcurrentApprovals_OnlyOneSucceeds_AndOnlyOneActiveDeviceRemains()
    {
        using var db = new SqliteDatabase();
        var (employeeId, orgId, requestId) = await SeedPendingRequestAsync(db);
        var managerId = Guid.NewGuid();

        async Task<bool> ApproveInOwnContextAsync()
        {
            try
            {
                await using var context = db.CreateContext();
                var repo = new DeviceReplacementRequestRepository(context);
                var result = await repo.ApproveAsync(requestId, "device-B", managerId);
                return result != null;
            }
            catch
            {
                return false;
            }
        }

        var results = await Task.WhenAll(ApproveInOwnContextAsync(), ApproveInOwnContextAsync());

        Assert.Equal(1, results.Count(x => x));

        await using var verify = db.CreateContext();
        var devices = await verify.TrustedDevices.Where(x => x.EmployeeId == employeeId).ToListAsync();
        Assert.Equal(2, devices.Count);
        Assert.Single(devices, x => x.RevokedAtUtc == null);
        Assert.Equal("device-B", devices.Single(x => x.RevokedAtUtc == null).DeviceId);
        Assert.NotNull(devices.Single(x => x.DeviceId == "device-A").RevokedAtUtc);

        var stored = await verify.DeviceReplacementRequests.SingleAsync(x => x.Id == requestId);
        Assert.Equal(DeviceReplacementRequest.DeviceReplacementRequestStatus.Approved, stored.Status);
        Assert.NotNull(stored.ApprovedAtUtc);
    }

    [Fact]
    public async Task ApprovingAnAlreadyApprovedRequest_Fails_AndKeepsSingleActiveDevice()
    {
        using var db = new SqliteDatabase();
        var (employeeId, orgId, requestId) = await SeedPendingRequestAsync(db);
        var managerId = Guid.NewGuid();

        await using (var first = db.CreateContext())
        {
            var repo = new DeviceReplacementRequestRepository(first);
            Assert.NotNull(await repo.ApproveAsync(requestId, "device-B", managerId));
        }

        await using (var second = db.CreateContext())
        {
            var repo = new DeviceReplacementRequestRepository(second);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => repo.ApproveAsync(requestId, "device-B", managerId));
        }

        await using var verify = db.CreateContext();
        Assert.Single(await verify.TrustedDevices
            .Where(x => x.EmployeeId == employeeId && x.RevokedAtUtc == null)
            .ToListAsync());
    }

    [Fact]
    public async Task ConcurrentSubmits_CannotCreateTwoPendingRequests()
    {
        using var db = new SqliteDatabase();
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();

        await using (var seed = db.CreateContext())
        {
            var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(seed));
            await deviceService.RegisterDeviceAsync(employeeId, "device-A");
        }

        async Task<bool> SubmitInOwnContextAsync()
        {
            try
            {
                await using var context = db.CreateContext();
                var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
                var repo = new DeviceReplacementRequestRepository(context);
                var submit = new SubmitDeviceReplacementRequest(
                    repo,
                    deviceService,
                    new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
                    new FakeCurrentUser { UserId = Guid.NewGuid(), OrganizationId = orgId, Roles = new List<string> { "Employee" } });

                await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
                {
                    NewDeviceId = "device-B",
                    ReplacementReason = "گوشی جدید"
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        var results = await Task.WhenAll(SubmitInOwnContextAsync(), SubmitInOwnContextAsync());

        Assert.Equal(1, results.Count(x => x));

        await using var verify = db.CreateContext();
        var pending = await verify.DeviceReplacementRequests
            .Where(x => x.EmployeeId == employeeId && x.Status == DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
            .ToListAsync();
        Assert.Single(pending);
    }

    [Fact]
    public async Task ConcurrentFirstDeviceRegistration_CannotCreateTwoActiveDevices()
    {
        using var db = new SqliteDatabase();
        var employeeId = Guid.NewGuid();

        async Task<bool> RegisterInOwnContextAsync(string deviceId)
        {
            try
            {
                await using var context = db.CreateContext();
                var service = new TrustedDeviceService(new TrustedDeviceRepository(context));
                await service.RegisterDeviceAsync(employeeId, deviceId);
                return true;
            }
            catch
            {
                return false;
            }
        }

        var results = await Task.WhenAll(
            RegisterInOwnContextAsync("device-A"),
            RegisterInOwnContextAsync("device-B"));

        Assert.Equal(1, results.Count(x => x));

        await using var verify = db.CreateContext();
        var active = await verify.TrustedDevices
            .Where(x => x.EmployeeId == employeeId && x.RevokedAtUtc == null)
            .ToListAsync();
        Assert.Single(active);
    }
}