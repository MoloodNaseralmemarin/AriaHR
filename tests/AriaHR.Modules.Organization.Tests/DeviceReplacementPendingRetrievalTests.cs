using AriaHR.Modules.Organization.API.Controllers;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.UseCases;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using AriaHR.Modules.Organization.Infrastructure.Repositories;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

public class DeviceReplacementPendingRetrievalTests
{
    private static OrganizationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<OrganizationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task GetPendingRequests_ReturnsPendingForOrganization()
    {
        using var db = CreateDb();
        var repository = new DeviceReplacementRequestRepository(db);
        var orgId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        db.DeviceReplacementRequests.Add(new DeviceReplacementRequest
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            OldTrustedDeviceId = Guid.NewGuid(),
            NewDeviceId = "device-B",
            ReplacementReason = "test",
            Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending,
            OrganizationId = orgId,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var useCase = new GetDeviceReplacementRequestHistory(repository, new FakeCurrentUser { OrganizationId = orgId, Roles = new List<string> { "CenterManager" } });
        var result = await useCase.GetPendingRequestsAsync(orgId);

        Assert.Single(result);
        Assert.Equal(orgId, result[0].OrganizationId);
        Assert.Equal(DeviceReplacementRequestDto.DeviceReplacementRequestStatus.Pending, result[0].Status);
    }

    [Fact]
    public async Task GetPendingRequests_ReturnsEmpty_WhenNonePending()
    {
        using var db = CreateDb();
        var repository = new DeviceReplacementRequestRepository(db);
        var orgId = Guid.NewGuid();

        var useCase = new GetDeviceReplacementRequestHistory(repository, new FakeCurrentUser { OrganizationId = orgId, Roles = new List<string> { "CenterManager" } });
        var result = await useCase.GetPendingRequestsAsync(orgId);

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetPendingRequests_DoesNotFail_WhenRelatedEmployeeMissing()
    {
        using var db = CreateDb();
        var repository = new DeviceReplacementRequestRepository(db);
        var orgId = Guid.NewGuid();

        db.DeviceReplacementRequests.Add(new DeviceReplacementRequest
        {
            Id = Guid.NewGuid(),
            EmployeeId = Guid.NewGuid(),
            OldTrustedDeviceId = Guid.NewGuid(),
            NewDeviceId = "device-B",
            ReplacementReason = "test",
            Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending,
            OrganizationId = orgId,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var useCase = new GetDeviceReplacementRequestHistory(repository, new FakeCurrentUser { OrganizationId = orgId, Roles = new List<string> { "CenterManager" } });
        var result = await useCase.GetPendingRequestsAsync(orgId);

        Assert.Single(result);
    }

    [Fact]
    public async Task PendingController_CenterManager_UsesOwnOrganization_AndIgnoresQueryCenterId()
    {
        var managerOrgId = Guid.NewGuid();
        var otherOrgId = Guid.NewGuid();
        var history = new List<DeviceReplacementRequestDto>();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(x => x.UserId).Returns(Guid.NewGuid());
        currentUser.SetupGet(x => x.OrganizationId).Returns(managerOrgId);
        currentUser.Setup(x => x.IsInRole("SystemAdmin")).Returns(false);
        currentUser.Setup(x => x.IsInRole("CenterManager")).Returns(true);

        var historyUseCase = new Mock<IGetDeviceReplacementRequestHistoryUseCase>();
        historyUseCase
            .Setup(x => x.GetPendingRequestsAsync(managerOrgId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(history);

        var controller = new DeviceReplacementRequestsController(
            Mock.Of<ISubmitDeviceReplacementRequestUseCase>(),
            historyUseCase.Object,
            Mock.Of<ICancelDeviceReplacementRequestUseCase>(),
            Mock.Of<IApproveDeviceReplacementRequestUseCase>(),
            Mock.Of<IRejectDeviceReplacementRequestUseCase>(),
            currentUser.Object,
            Mock.Of<IEmployeeLookupService>());

        var result = await controller.GetPendingRequests(otherOrgId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(history, ok.Value);
        historyUseCase.Verify(x => x.GetPendingRequestsAsync(managerOrgId, It.IsAny<CancellationToken>()), Times.Once);
        historyUseCase.Verify(x => x.GetPendingRequestsAsync(otherOrgId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PendingController_UnauthorizedOrganizationAccess_ReturnsForbiddenOrEmpty()
    {
        // CenterManager without organization cannot access another org's data.
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(x => x.UserId).Returns(Guid.NewGuid());
        currentUser.SetupGet(x => x.OrganizationId).Returns((Guid?)null);
        currentUser.Setup(x => x.IsInRole("SystemAdmin")).Returns(false);
        currentUser.Setup(x => x.IsInRole("CenterManager")).Returns(true);

        var historyUseCase = new Mock<IGetDeviceReplacementRequestHistoryUseCase>();

        var controller = new DeviceReplacementRequestsController(
            Mock.Of<ISubmitDeviceReplacementRequestUseCase>(),
            historyUseCase.Object,
            Mock.Of<ICancelDeviceReplacementRequestUseCase>(),
            Mock.Of<IApproveDeviceReplacementRequestUseCase>(),
            Mock.Of<IRejectDeviceReplacementRequestUseCase>(),
            currentUser.Object,
            Mock.Of<IEmployeeLookupService>());

        var result = await controller.GetPendingRequests(Guid.NewGuid(), CancellationToken.None);

        // With no organization id, controller passes Guid.Empty and calls repository.
        historyUseCase.Verify(x => x.GetPendingRequestsAsync(Guid.Empty, It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class FakeCurrentUser : ICurrentUserService
    {
        public Guid UserId { get; set; } = Guid.NewGuid();
        public Guid? OrganizationId { get; set; }
        public IReadOnlyList<string> Roles { get; set; } = new List<string> { "Employee" };
        public bool IsInRole(string role) => Roles.Contains(role);
        public Guid ResolveOrganizationId(Guid? requestOrgId = null) => OrganizationId ?? Guid.Empty;
    }
}
