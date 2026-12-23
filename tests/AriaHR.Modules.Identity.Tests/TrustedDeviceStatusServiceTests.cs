using AriaHR.Modules.Identity.Application.Repositories;
using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Repositories;
using AriaHR.Modules.Identity.Infrastructure.Services;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

using TrustedDevice = AriaHR.Modules.Identity.Domain.Entities.TrustedDevice;

namespace AriaHR.Modules.Identity.Tests;

public class TrustedDeviceStatusServiceTests
{
    private sealed class FakePendingReplacementLookup : IPendingDeviceReplacementLookupService
    {
        public bool HasPending { get; set; }

        public Task<bool> HasPendingReplacementAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
            => Task.FromResult(HasPending);
    }

    private static IdentityDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static TrustedDevice CreateDevice(
        Guid organizationId,
        Guid employeeId,
        Guid userId,
        string status,
        DateTime createdAtUtc,
        string? deviceName = "Phone")
    {
        return new TrustedDevice
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            UserId = userId,
            Platform = "Android",
            DeviceName = deviceName,
            PublicKey = "public-key",
            KeyAlgorithm = "RS256",
            PublicKeyThumbprint = Guid.NewGuid().ToString("N"),
            DeviceIdentifierHash = Guid.NewGuid().ToString("N"),
            Status = status,
            CreatedAtUtc = createdAtUtc,
            ActivatedAtUtc = status == "Active" ? createdAtUtc : null,
            RevocationReason = status == "Revoked" ? "Revoked by admin" : null
        };
    }

    [Fact]
    public async Task GetStatus_NoRegisteredDevice_ReturnsUnknownAndNotAllowed()
    {
        using var context = CreateContext();
        var service = new TrustedDeviceStatusService(new TrustedDeviceRepository(context));

        var result = await service.GetStatusAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal("Unknown", result.ApprovalStatus);
        Assert.False(result.IsAttendanceAllowed);
        Assert.False(result.IsCurrentDeviceTrusted);
        Assert.Null(result.DeviceId);
    }

    [Fact]
    public async Task GetStatus_AuthorizedActiveDevice_ReturnsApprovedAndAllowed()
    {
        using var context = CreateContext();
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        context.TrustedDevices.Add(CreateDevice(orgId, employeeId, userId, "Active", DateTime.UtcNow));
        await context.SaveChangesAsync();

        var service = new TrustedDeviceStatusService(
            new TrustedDeviceRepository(context),
            new FakePendingReplacementLookup { HasPending = false });

        var result = await service.GetStatusAsync(userId, employeeId, orgId);

        Assert.Equal("Approved", result.ApprovalStatus);
        Assert.True(result.IsAttendanceAllowed);
        Assert.True(result.IsCurrentDeviceTrusted);
        Assert.Null(result.PendingRequestStatus);
        Assert.NotNull(result.DeviceId);
    }

    [Fact]
    public async Task GetStatus_ActiveDeviceWithPendingReplacement_ReportsPendingRequest()
    {
        using var context = CreateContext();
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        context.TrustedDevices.Add(CreateDevice(orgId, employeeId, userId, "Active", DateTime.UtcNow));
        await context.SaveChangesAsync();

        var service = new TrustedDeviceStatusService(
            new TrustedDeviceRepository(context),
            new FakePendingReplacementLookup { HasPending = true });

        var result = await service.GetStatusAsync(userId, employeeId, orgId);

        Assert.Equal("Approved", result.ApprovalStatus);
        Assert.True(result.IsAttendanceAllowed);
        Assert.Equal("Pending", result.PendingRequestStatus);
    }

    [Fact]
    public async Task GetStatus_RevokedDevice_ReturnsRevokedAndNotAllowed()
    {
        using var context = CreateContext();
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        context.TrustedDevices.Add(CreateDevice(orgId, employeeId, userId, "Revoked", DateTime.UtcNow));
        await context.SaveChangesAsync();

        var service = new TrustedDeviceStatusService(new TrustedDeviceRepository(context));

        var result = await service.GetStatusAsync(userId, employeeId, orgId);

        Assert.Equal("Revoked", result.ApprovalStatus);
        Assert.False(result.IsAttendanceAllowed);
        Assert.False(result.IsCurrentDeviceTrusted);
        Assert.Equal("Revoked by admin", result.RejectionReason);
    }

    [Fact]
    public async Task GetStatus_PendingDevice_ReturnsPendingAndNotAllowed()
    {
        using var context = CreateContext();
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        context.TrustedDevices.Add(CreateDevice(orgId, employeeId, userId, "Pending", DateTime.UtcNow));
        await context.SaveChangesAsync();

        var service = new TrustedDeviceStatusService(new TrustedDeviceRepository(context));

        var result = await service.GetStatusAsync(userId, employeeId, orgId);

        Assert.Equal("Pending", result.ApprovalStatus);
        Assert.Equal("Pending", result.PendingRequestStatus);
        Assert.False(result.IsAttendanceAllowed);
    }

    [Fact]
    public async Task GetStatus_ApprovedReplacement_ReturnsNewActiveDeviceApproved()
    {
        using var context = CreateContext();
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var oldDeviceTime = DateTime.UtcNow.AddDays(-2);

        context.TrustedDevices.Add(CreateDevice(orgId, employeeId, userId, "Replaced", oldDeviceTime, "Old Phone"));
        context.TrustedDevices.Add(CreateDevice(orgId, employeeId, userId, "Active", DateTime.UtcNow, "New Phone"));
        await context.SaveChangesAsync();

        var service = new TrustedDeviceStatusService(
            new TrustedDeviceRepository(context),
            new FakePendingReplacementLookup { HasPending = false });

        var result = await service.GetStatusAsync(userId, employeeId, orgId);

        Assert.Equal("Approved", result.ApprovalStatus);
        Assert.True(result.IsAttendanceAllowed);
        Assert.Equal("New Phone", result.DeviceName);
    }

    [Fact]
    public async Task GetStatus_RepositoryFailure_IsNotHidden()
    {
        var service = new TrustedDeviceStatusService(new ThrowingRepository());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.GetStatusAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
    }

    private sealed class ThrowingRepository : ITrustedDeviceRepository
    {
        public Task<TrustedDevice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Invalid column name 'DeviceIdentifierHash'.");

        public Task<TrustedDevice?> GetActiveByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Invalid column name 'DeviceIdentifierHash'.");

        public Task<TrustedDevice?> GetByThumbprintAsync(string publicKeyThumbprint, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Invalid column name 'DeviceIdentifierHash'.");

        public Task<IReadOnlyList<TrustedDevice>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Invalid column name 'DeviceIdentifierHash'.");

        public Task<IReadOnlyList<TrustedDevice>> GetByEmployeeAsync(Guid organizationId, Guid employeeId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("Invalid column name 'DeviceIdentifierHash'.");

        public Task AddAsync(TrustedDevice device, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(TrustedDevice device, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void ClearChanges() { }
    }
}
