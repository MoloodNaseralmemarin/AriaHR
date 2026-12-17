using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Application.Services;
using AriaHR.Modules.Organization.Application.UseCases;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

public class DeviceBindingAndReplacementTests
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

    private static OrganizationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new OrganizationDbContext(options);
    }

    [Fact]
    public async Task RegisterDevice_PersistsActiveDevice_WithoutApproval()
    {
        using var context = CreateContext();
        var repository = new TrustedDeviceRepository(context);
        var service = new TrustedDeviceService(repository);
        var employeeId = Guid.NewGuid();

        var registered = await service.RegisterDeviceAsync(employeeId, "device-A");

        Assert.NotNull(registered);
        Assert.True(await service.ValidateDeviceAsync(employeeId, "device-A"));
        Assert.False(await service.ValidateDeviceAsync(employeeId, "device-B"));

        var active = await service.GetActiveDeviceAsync(employeeId);
        Assert.NotNull(active);
        Assert.Equal("device-A", active!.DeviceId);
    }

    [Fact]
    public async Task RegisterDevice_WhenActiveDeviceExists_Throws()
    {
        using var context = CreateContext();
        var service = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var employeeId = Guid.NewGuid();
        await service.RegisterDeviceAsync(employeeId, "device-A");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RegisterDeviceAsync(employeeId, "device-B"));
    }

    [Fact]
    public async Task ReplaceDevice_RevokesOldAndActivatesNew_KeepsHistory()
    {
        using var context = CreateContext();
        var service = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var employeeId = Guid.NewGuid();
        await service.RegisterDeviceAsync(employeeId, "device-A");

        await service.ReplaceDeviceAsync(employeeId, "device-B");

        Assert.False(await service.ValidateDeviceAsync(employeeId, "device-A"));
        Assert.True(await service.ValidateDeviceAsync(employeeId, "device-B"));

        var all = await context.TrustedDevices.Where(x => x.EmployeeId == employeeId).ToListAsync();
        Assert.Equal(2, all.Count);
        Assert.NotNull(all.Single(x => x.DeviceId == "device-A").RevokedAtUtc);
        Assert.Null(all.Single(x => x.DeviceId == "device-B").RevokedAtUtc);
    }

    [Fact]
    public async Task SubmitReplacement_DoesNotActivateNewDevice_AndBlocksDuplicates()
    {
        using var context = CreateContext();
        var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var repository = new DeviceReplacementRequestRepository(context);
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await deviceService.RegisterDeviceAsync(employeeId, "device-A");

        var useCase = new SubmitDeviceReplacementRequest(
            repository,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = userId, OrganizationId = orgId });

        var dto = new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید"
        };

        var result = await useCase.ExecuteAsync(dto);

        Assert.Equal(DeviceReplacementRequestDto.DeviceReplacementRequestStatus.Pending, result.Status);
        Assert.True(await deviceService.ValidateDeviceAsync(employeeId, "device-A"));
        Assert.False(await deviceService.ValidateDeviceAsync(employeeId, "device-B"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.ExecuteAsync(dto));
    }

    [Fact]
    public async Task ApproveReplacement_RevokesOldActivatesNew_MarksApproved()
    {
        using var context = CreateContext();
        var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var requestRepository = new DeviceReplacementRequestRepository(context);
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        await deviceService.RegisterDeviceAsync(employeeId, "device-A");

        var submit = new SubmitDeviceReplacementRequest(
            requestRepository,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = Guid.NewGuid(), OrganizationId = orgId });

        var pending = await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید"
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
        Assert.Equal(managerId, result.ApprovedByUserId);
        Assert.NotNull(result.ApprovedAtUtc);
        Assert.False(await deviceService.ValidateDeviceAsync(employeeId, "device-A"));
        Assert.True(await deviceService.ValidateDeviceAsync(employeeId, "device-B"));
    }

    [Fact]
    public async Task ApproveReplacement_FromAnotherCenter_IsRejected()
    {
        using var context = CreateContext();
        var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var requestRepository = new DeviceReplacementRequestRepository(context);
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        await deviceService.RegisterDeviceAsync(employeeId, "device-A");

        var submit = new SubmitDeviceReplacementRequest(
            requestRepository,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = Guid.NewGuid(), OrganizationId = orgId });

        var pending = await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید"
        });

        var approve = new ApproveDeviceReplacementRequest(
            requestRepository,
            new FakeCurrentUser
            {
                UserId = Guid.NewGuid(),
                OrganizationId = Guid.NewGuid(),
                Roles = new List<string> { "CenterManager" }
            });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => approve.ExecuteAsync(
            new ApproveDeviceReplacementRequestDto { RequestId = pending.Id, NewDeviceId = "device-B" }));

        Assert.True(await deviceService.ValidateDeviceAsync(employeeId, "device-A"));
    }

    [Fact]
    public async Task RejectReplacement_KeepsExistingDevice_AndRecordsReason()
    {
        using var context = CreateContext();
        var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var requestRepository = new DeviceReplacementRequestRepository(context);
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        await deviceService.RegisterDeviceAsync(employeeId, "device-A");

        var submit = new SubmitDeviceReplacementRequest(
            requestRepository,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = Guid.NewGuid(), OrganizationId = orgId });

        var pending = await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید"
        });

        var reject = new RejectDeviceReplacementRequest(
            requestRepository,
            new FakeCurrentUser
            {
                UserId = managerId,
                OrganizationId = orgId,
                Roles = new List<string> { "CenterManager" }
            });

        var result = await reject.ExecuteAsync(new RejectDeviceReplacementRequestDto
        {
            RequestId = pending.Id,
            RejectionReason = "دلیل کافی نیست"
        });

        Assert.Equal(DeviceReplacementRequestDto.DeviceReplacementRequestStatus.Rejected, result.Status);
        Assert.Equal("دلیل کافی نیست", result.RejectionReason);
        Assert.Equal(managerId, result.RejectedByUserId);
        Assert.True(await deviceService.ValidateDeviceAsync(employeeId, "device-A"));
        Assert.False(await deviceService.ValidateDeviceAsync(employeeId, "device-B"));
    }

    [Fact]
    public async Task CancelReplacement_EmployeeResolvesOwnRequestFromUserId_MarksCancelled()
    {
        using var context = CreateContext();
        var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var requestRepository = new DeviceReplacementRequestRepository(context);
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await deviceService.RegisterDeviceAsync(employeeId, "device-A");

        var submit = new SubmitDeviceReplacementRequest(
            requestRepository,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = userId, OrganizationId = orgId });

        var pending = await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید"
        });

        var cancel = new CancelDeviceReplacementRequest(
            requestRepository,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = userId, OrganizationId = orgId, Roles = new List<string> { "Employee" } });

        var result = await cancel.ExecuteAsync(pending.Id, userId);

        Assert.Equal(DeviceReplacementRequestDto.DeviceReplacementRequestStatus.Cancelled, result.Status);
        Assert.True(await deviceService.ValidateDeviceAsync(employeeId, "device-A"));
    }

    [Fact]
    public async Task ApproveReplacement_Failure_DoesNotLeavePartialChange()
    {
        using var context = CreateContext();
        var requestRepository = new DeviceReplacementRequestRepository(context);
        var deviceService = new TrustedDeviceService(new TrustedDeviceRepository(context));
        var employeeId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        await deviceService.RegisterDeviceAsync(employeeId, "device-A");

        var submit = new SubmitDeviceReplacementRequest(
            requestRepository,
            deviceService,
            new FakeEmployeeLookup { EmployeeId = employeeId, OrganizationId = orgId },
            new FakeCurrentUser { UserId = Guid.NewGuid(), OrganizationId = orgId });

        var pending = await submit.ExecuteAsync(new SubmitDeviceReplacementRequestDto
        {
            NewDeviceId = "device-B",
            ReplacementReason = "گوشی جدید"
        });

        // Remove the active device to force the swap to fail.
        var active = await context.TrustedDevices.SingleAsync(x => x.EmployeeId == employeeId);
        context.TrustedDevices.Remove(active);
        await context.SaveChangesAsync();

        var approve = new ApproveDeviceReplacementRequest(
            requestRepository,
            new FakeCurrentUser
            {
                UserId = Guid.NewGuid(),
                OrganizationId = orgId,
                Roles = new List<string> { "CenterManager" }
            });

        await Assert.ThrowsAsync<InvalidOperationException>(() => approve.ExecuteAsync(
            new ApproveDeviceReplacementRequestDto { RequestId = pending.Id, NewDeviceId = "device-B" }));

        context.ChangeTracker.Clear();
        var stored = await context.DeviceReplacementRequests.SingleAsync(x => x.Id == pending.Id);
        Assert.Equal(DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending, stored.Status);
        Assert.False(await context.TrustedDevices.AnyAsync(x => x.EmployeeId == employeeId && x.DeviceId == "device-B"));
    }
}