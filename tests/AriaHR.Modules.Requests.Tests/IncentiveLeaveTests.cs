using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.Repositories;
using AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveEntitlement;
using AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.ApproveIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.RejectIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.CancelIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveBalance;
using AriaHR.Modules.Requests.Domain.Entities;
using AriaHR.Modules.Requests.Domain.Enums;
using AriaHR.Modules.Requests.Infrastructure.Persistence;
using AriaHR.Modules.Requests.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AriaHR.Modules.Requests.Tests;

public class IncentiveLeaveTests
{
    private RequestsDbContext CreateDbContext() =>
        new RequestsDbContext(new DbContextOptionsBuilder<RequestsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private class MockEmployeeLookupService : IEmployeeLookupService
    {
        private readonly Guid _employeeId;
        private readonly Guid _organizationId;
        public MockEmployeeLookupService(Guid employeeId, Guid organizationId) { _employeeId = employeeId; _organizationId = organizationId; }
        public Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeDetailsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            if (userId == Guid.Empty) return Task.FromResult<(Guid, Guid)?>(null);
            return Task.FromResult<(Guid, Guid)?>((_employeeId, _organizationId));
        }
        public Task<Guid?> GetEmployeeOrganizationAsync(Guid employeeId, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(employeeId == _employeeId ? _organizationId : null);

        public Task<IReadOnlyDictionary<Guid, (string FirstName, string LastName, string FullName)>> GetEmployeeNamesByIdsAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, (string, string, string)>>(new Dictionary<Guid, (string, string, string)>());
    }

    private async Task<IncentiveLeaveEntitlement> SeedEntitlement(RequestsDbContext db, Guid orgId, Guid employeeId, IncentiveLeavePeriod period = IncentiveLeavePeriod.Monthly, IncentiveLeaveUnit unit = IncentiveLeaveUnit.Hours, decimal allocated = 10m, bool active = true)
    {
        var ent = new IncentiveLeaveEntitlement
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = employeeId,
            Period = period,
            Unit = unit,
            AllocatedAmount = allocated,
            EffectiveStartDate = new DateOnly(2026, 1, 1),
            IsActive = active,
            AutoApproveLateArrival = true,
            AutoApproveEarlyDeparture = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.IncentiveLeaveEntitlements.Add(ent);
        await db.SaveChangesAsync();
        return ent;
    }

    [Fact]
    public async Task CreateEntitlement_Succeeds()
    {
        using var db = CreateDbContext();
        var repo = new IncentiveLeaveEntitlementRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var uc = new CreateIncentiveLeaveEntitlementUseCase(repo, new MockEmployeeLookupService(empId, orgId));
        var req = new CreateIncentiveLeaveEntitlementRequest
        {
            EmployeeId = empId,
            OrganizationId = orgId,
            Period = IncentiveLeavePeriod.Monthly,
            Unit = IncentiveLeaveUnit.Hours,
            AllocatedAmount = 8,
            EffectiveStartDate = new DateOnly(2026, 1, 1)
        };
        var res = await uc.ExecuteAsync(req, userId, orgId, false);
        Assert.Equal(empId, res.EmployeeId);
        Assert.Equal(8m, res.AllocatedAmount);
        Assert.True(res.IsActive);
    }

    [Fact]
    public async Task CreateEntitlement_CrossOrg_ThrowsUnauthorized()
    {
        using var db = CreateDbContext();
        var repo = new IncentiveLeaveEntitlementRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var uc = new CreateIncentiveLeaveEntitlementUseCase(repo, new MockEmployeeLookupService(empId, orgB));
        var req = new CreateIncentiveLeaveEntitlementRequest
        {
            EmployeeId = empId,
            OrganizationId = orgB,
            Period = IncentiveLeavePeriod.Monthly,
            Unit = IncentiveLeaveUnit.Hours,
            AllocatedAmount = 8,
            EffectiveStartDate = new DateOnly(2026, 1, 1)
        };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => uc.ExecuteAsync(req, userId, orgA, false));
    }

    [Fact]
    public async Task CreateEntitlement_EmployeeFromDifferentOrganization_ThrowsUnauthorized()
    {
        using var db = CreateDbContext();
        var repo = new IncentiveLeaveEntitlementRepository(db);
        var employeeId = Guid.NewGuid();
        var managerOrganizationId = Guid.NewGuid();
        var employeeOrganizationId = Guid.NewGuid();
        var useCase = new CreateIncentiveLeaveEntitlementUseCase(
            repo,
            new MockEmployeeLookupService(employeeId, employeeOrganizationId));

        var request = new CreateIncentiveLeaveEntitlementRequest
        {
            EmployeeId = employeeId,
            Period = IncentiveLeavePeriod.Monthly,
            Unit = IncentiveLeaveUnit.Hours,
            AllocatedAmount = 8,
            EffectiveStartDate = new DateOnly(2026, 1, 1)
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            useCase.ExecuteAsync(request, Guid.NewGuid(), managerOrganizationId, false));
    }

    [Fact]
    public async Task LateArrival_AutoApprove_ConsumesQuota()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgId, empId, allocated: 5);
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        var req = new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 2,
            Date = new DateOnly(2026, 12, 10)
        };
        var res = await createUsage.ExecuteAsync(req, userId);
        Assert.Equal(RequestStatus.Approved, res.Status);

        var balanceUc = new GetIncentiveLeaveBalanceUseCase(entRepo, usageRepo);
        var bal = await balanceUc.ExecuteAsync(ent.Id, userId, orgId, false);
        Assert.Equal(2m, bal.UsedAmount);
        Assert.Equal(3m, bal.RemainingAmount);
    }

    [Fact]
    public async Task PendingFullDayRequests_ReserveQuotaAndPreventOverAllocation()
    {
        using var db = CreateDbContext();
        var entitlementRepository = new IncentiveLeaveEntitlementRepository(db);
        var usageRepository = new IncentiveLeaveUsageRepository(db);
        var employeeId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var entitlement = await SeedEntitlement(
            db,
            organizationId,
            employeeId,
            unit: IncentiveLeaveUnit.Days,
            allocated: 1m);
        var useCase = new CreateIncentiveLeaveUsageUseCase(
            entitlementRepository,
            usageRepository,
            new MockEmployeeLookupService(employeeId, organizationId));

        var first = await useCase.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = entitlement.Id,
            UsageType = IncentiveLeaveUsageType.FullDayAbsence,
            Amount = 0.75m,
            Date = new DateOnly(2026, 12, 10),
            IdempotencyKey = "pending-1"
        }, userId);

        Assert.Equal(RequestStatus.Pending, first.Status);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
            {
                EntitlementId = entitlement.Id,
                UsageType = IncentiveLeaveUsageType.FullDayAbsence,
                Amount = 0.5m,
                Date = new DateOnly(2026, 12, 11),
                IdempotencyKey = "pending-2"
            }, userId));
    }

    [Fact]
    public async Task IdempotencyKey_CannotBeReusedWithDifferentPayload()
    {
        using var db = CreateDbContext();
        var entitlementRepository = new IncentiveLeaveEntitlementRepository(db);
        var usageRepository = new IncentiveLeaveUsageRepository(db);
        var employeeId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var entitlement = await SeedEntitlement(db, organizationId, employeeId, allocated: 10m);
        var useCase = new CreateIncentiveLeaveUsageUseCase(
            entitlementRepository,
            usageRepository,
            new MockEmployeeLookupService(employeeId, organizationId));

        var request = new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = entitlement.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 2m,
            Date = new DateOnly(2026, 12, 10),
            IdempotencyKey = "same-key"
        };

        await useCase.ExecuteAsync(request, userId);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            useCase.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
            {
                EntitlementId = entitlement.Id,
                UsageType = IncentiveLeaveUsageType.LateArrival,
                Amount = 3m,
                Date = request.Date,
                IdempotencyKey = "same-key"
            }, userId));
    }

    [Fact]
    public async Task UsageTypeMustMatchEntitlementUnit()
    {
        using var db = CreateDbContext();
        var entitlementRepository = new IncentiveLeaveEntitlementRepository(db);
        var usageRepository = new IncentiveLeaveUsageRepository(db);
        var employeeId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var entitlement = await SeedEntitlement(
            db,
            organizationId,
            employeeId,
            unit: IncentiveLeaveUnit.Hours);
        var useCase = new CreateIncentiveLeaveUsageUseCase(
            entitlementRepository,
            usageRepository,
            new MockEmployeeLookupService(employeeId, organizationId));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            useCase.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
            {
                EntitlementId = entitlement.Id,
                UsageType = IncentiveLeaveUsageType.FullDayAbsence,
                Amount = 1,
                Date = new DateOnly(2026, 12, 10)
            }, userId));
    }

    [Fact]
    public async Task FullDay_RequiresApproval_ThenApprove_Deducts()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgId, empId, allocated: 5, unit: IncentiveLeaveUnit.Days);
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        var req = new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.FullDayAbsence,
            Amount = 1,
            Date = new DateOnly(2026, 12, 10)
        };
        var res = await createUsage.ExecuteAsync(req, userId);
        Assert.Equal(RequestStatus.Pending, res.Status);

        // balance should not include pending
        var balanceUc = new GetIncentiveLeaveBalanceUseCase(entRepo, usageRepo);
        var balBefore = await balanceUc.ExecuteAsync(ent.Id, userId, orgId, false);
        Assert.Equal(0m, balBefore.UsedAmount);

        var approveUc = new ApproveIncentiveLeaveUsageUseCase(entRepo, usageRepo);
        var approved = await approveUc.ExecuteAsync(res.Id, managerId, orgId, false);
        Assert.Equal(RequestStatus.Approved, approved.Status);

        var balAfter = await balanceUc.ExecuteAsync(ent.Id, userId, orgId, false);
        Assert.Equal(1m, balAfter.UsedAmount);
        Assert.Equal(4m, balAfter.RemainingAmount);
    }

    [Fact]
    public async Task Rejected_DoesNotConsumeQuota()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgId, empId, allocated: 5, unit: IncentiveLeaveUnit.Days);
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        var req = new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.FullDayAbsence,
            Amount = 1,
            Date = new DateOnly(2026, 12, 10)
        };
        var res = await createUsage.ExecuteAsync(req, userId);

        var rejectUc = new RejectIncentiveLeaveUsageUseCase(usageRepo);
        await rejectUc.ExecuteAsync(res.Id, "not allowed", managerId, orgId, false);

        var balanceUc = new GetIncentiveLeaveBalanceUseCase(entRepo, usageRepo);
        var bal = await balanceUc.ExecuteAsync(ent.Id, userId, orgId, false);
        Assert.Equal(0m, bal.UsedAmount);
    }

    [Fact]
    public async Task Cancelled_Approved_RestoresQuota()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgId, empId, allocated: 5, unit: IncentiveLeaveUnit.Hours);
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        var req = new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 2,
            Date = new DateOnly(2026, 12, 10)
        };
        var res = await createUsage.ExecuteAsync(req, userId);
        Assert.Equal(RequestStatus.Approved, res.Status);

        var cancelUc = new CancelIncentiveLeaveUsageUseCase(usageRepo, lookup);
        await cancelUc.ExecuteAsync(res.Id, userId);

        var balanceUc = new GetIncentiveLeaveBalanceUseCase(entRepo, usageRepo);
        var bal = await balanceUc.ExecuteAsync(ent.Id, userId, orgId, false);
        Assert.Equal(0m, bal.UsedAmount);
        Assert.Equal(5m, bal.RemainingAmount);
    }

    [Fact]
    public async Task ExceedsQuota_Throws()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgId, empId, allocated: 3);
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        await createUsage.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 2,
            Date = new DateOnly(2026, 12, 10)
        }, userId);

        await Assert.ThrowsAsync<InvalidOperationException>(() => createUsage.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 2,
            Date = new DateOnly(2026, 12, 11)
        }, userId));
    }

    [Fact]
    public async Task Idempotency_NoDuplicate()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgId, empId, allocated: 5);
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        var key = "abc-123";
        var r1 = await createUsage.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 1,
            Date = new DateOnly(2026, 12, 10),
            IdempotencyKey = key
        }, userId);
        var r2 = await createUsage.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 1,
            Date = new DateOnly(2026, 12, 10),
            IdempotencyKey = key
        }, userId);
        Assert.Equal(r1.Id, r2.Id);
    }

    [Fact]
    public async Task InactiveEntitlement_Throws()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgId, empId, active: false);
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        await Assert.ThrowsAsync<InvalidOperationException>(() => createUsage.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 1,
            Date = new DateOnly(2026, 12, 10)
        }, userId));
    }

    [Fact]
    public async Task ExpiredEntitlement_Throws()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgId = Guid.NewGuid();
        var ent = new IncentiveLeaveEntitlement
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            EmployeeId = empId,
            Period = IncentiveLeavePeriod.Monthly,
            Unit = IncentiveLeaveUnit.Hours,
            AllocatedAmount = 5,
            EffectiveStartDate = new DateOnly(2026, 1, 1),
            ExpirationDate = new DateOnly(2026, 1, 31),
            IsActive = true,
            AutoApproveLateArrival = true,
            AutoApproveEarlyDeparture = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.IncentiveLeaveEntitlements.Add(ent);
        await db.SaveChangesAsync();
        var lookup = new MockEmployeeLookupService(empId, orgId);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        await Assert.ThrowsAsync<InvalidOperationException>(() => createUsage.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 1,
            Date = new DateOnly(2026, 12, 10)
        }, userId));
    }

    [Fact]
    public async Task CrossOrgAccess_ThrowsUnauthorized()
    {
        using var db = CreateDbContext();
        var entRepo = new IncentiveLeaveEntitlementRepository(db);
        var usageRepo = new IncentiveLeaveUsageRepository(db);
        var userId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var orgA = Guid.NewGuid();
        var orgB = Guid.NewGuid();
        var ent = await SeedEntitlement(db, orgB, empId);
        var lookup = new MockEmployeeLookupService(empId, orgA);
        var createUsage = new CreateIncentiveLeaveUsageUseCase(entRepo, usageRepo, lookup);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => createUsage.ExecuteAsync(new CreateIncentiveLeaveUsageRequest
        {
            EntitlementId = ent.Id,
            UsageType = IncentiveLeaveUsageType.LateArrival,
            Amount = 1,
            Date = new DateOnly(2026, 12, 10)
        }, userId));
    }
}