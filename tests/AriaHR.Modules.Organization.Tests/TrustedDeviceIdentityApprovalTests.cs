using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.UseCases;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

public class TrustedDeviceIdentityApprovalTests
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
        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid, Guid)?>((EmployeeId, OrganizationId));
        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string, string, string)>>(new Dictionary<Guid, (string, string, string)>());
    }

    private static OrganizationDbContext CreateOrgContext() =>
        new(new DbContextOptionsBuilder<OrganizationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static IdentityDbContext CreateIdentityContext() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task ApproveReplacement_UpdatesIdentityTrustedDevice()
    {
        using var orgContext = CreateOrgContext();
        using var identityContext = CreateIdentityContext();

        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        // Seed an active Identity trusted device (authoritative for attendance).
        var identityDevice = new AriaHR.Modules.Identity.Domain.Entities.TrustedDevice
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = employeeId,
            UserId = userId,
            Platform = "iOS",
            PublicKey = "-----BEGIN PUBLIC KEY-----\nMIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAkAzerxZgExGFGx6lbnBt\nioWwFKsaP0Hcuix11Etb6NV3LOTHXPlfTXhWYSXTEzAf6WuaR6+NEXeq8Px4JlZX\nWJVg0Ebh99SA+Vw1TkpqPN9WHFO8zYT5SLGrr4cBaiIcESihO9hJc5G9glAkSHaD\nWT8a3eIy5zs5WCiggyhR69IOuitTs9w79MZGucSKeNk6Mdr/C6R1vVF8zHizmboE\nEeJDMTUu1V7LM0kHZ4/qA26YrWnVQvngupxzvI6YhCiypyOvNTrwzbEEnIns4ZVA\nwaVhfJrIL+oKc3B0T+CG1/U98062NntwbopJ4l73jMq599gJf9oXR8MwIBkYPgn6\nFwIDAQAB\n-----END PUBLIC KEY-----",
            KeyAlgorithm = "RS256",
            PublicKeyThumbprint = "thumb",
            DeviceIdentifierHash = "hash",
            Status = "Active",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };
        identityContext.TrustedDevices.Add(identityDevice);
        await identityContext.SaveChangesAsync();

        // Seed an Organization trusted device too (legacy).
        var orgDevice = new AriaHR.Modules.Organization.Domain.Entities.TrustedDevice
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            DeviceId = "device-A",
            RegisteredAtUtc = DateTime.UtcNow
        };
        orgContext.TrustedDevices.Add(orgDevice);
        await orgContext.SaveChangesAsync();

        var deviceService = new AriaHR.Modules.Organization.Application.Services.TrustedDeviceService(
            new AriaHR.Modules.Organization.Infrastructure.Repositories.TrustedDeviceRepository(orgContext));

        var requestRepository = new DeviceReplacementRequestRepository(orgContext, identityContext);

        var submit = new SubmitDeviceReplacementRequest(
            requestRepository,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = userId, OrganizationId = orgId });

        var pending = await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید",
            NewDevicePublicKey = identityDevice.PublicKey,
            NewDeviceKeyAlgorithm = "RS256",
            NewDevicePlatform = "Android"
        });

        var approve = new ApproveDeviceReplacementRequest(
            requestRepository,
            new FakeCurrentUser
            {
                UserId = managerId,
                OrganizationId = orgId,
                Roles = new List<string> { "CenterManager" }
            });

        var result = await approve.ExecuteAsync(new ApproveDeviceReplacementRequestDto
        {
            RequestId = pending.Id,
            NewDeviceId = "device-B"
        });

        Assert.Equal(DeviceReplacementRequestDto.DeviceReplacementRequestStatus.Approved, result.Status);

        // Identity: old device revoked, new active device present.
        var identityActive = await identityContext.TrustedDevices
            .FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.Status == "Active");
        Assert.NotNull(identityActive);
        Assert.NotEqual(identityDevice.Id, identityActive!.Id);
        Assert.Equal("Android", identityActive.Platform);

        var identityOld = await identityContext.TrustedDevices
            .FirstOrDefaultAsync(d => d.Id == identityDevice.Id);
        Assert.NotNull(identityOld);
        Assert.Equal("Replaced", identityOld!.Status);
        Assert.NotNull(identityOld.RevokedAtUtc);
    }
}
