using AriaHR.Modules.Organization.API.Controllers;
using AriaHR.Modules.Organization.Application.DTOs;
using AriaHR.Modules.Organization.Application.UseCases;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace AriaHR.Modules.Organization.Tests;

public class DeviceReplacementHistoryAuthorizationTests
{
    private static DeviceReplacementRequestsController CreateController(
        Mock<ICurrentUserService> currentUser,
        Mock<IEmployeeLookupService> employeeLookup,
        Mock<IGetDeviceReplacementRequestHistoryUseCase> history)
    {
        return new DeviceReplacementRequestsController(
            Mock.Of<ISubmitDeviceReplacementRequestUseCase>(),
            history.Object,
            Mock.Of<ICancelDeviceReplacementRequestUseCase>(),
            Mock.Of<IApproveDeviceReplacementRequestUseCase>(),
            Mock.Of<IRejectDeviceReplacementRequestUseCase>(),
            currentUser.Object,
            employeeLookup.Object);
    }

    [Fact]
    public async Task Employee_SeesOnlyOwnHistory()
    {
        var userId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var ownCenterId = Guid.NewGuid();
        var history = new List<DeviceReplacementRequestDto>
        {
            new() { Id = Guid.NewGuid(), EmployeeId = employeeId, OrganizationId = ownCenterId }
        };

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(x => x.UserId).Returns(userId);
        currentUser.Setup(x => x.IsInRole("SystemAdmin")).Returns(false);
        currentUser.Setup(x => x.IsInRole("CenterManager")).Returns(false);

        var employeeLookup = new Mock<IEmployeeLookupService>();
        employeeLookup
            .Setup(x => x.GetEmployeeDetailsByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((employeeId, ownCenterId));

        var historyUseCase = new Mock<IGetDeviceReplacementRequestHistoryUseCase>();
        historyUseCase
            .Setup(x => x.GetEmployeeHistoryAsync(employeeId, ownCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(history);

        var controller = CreateController(currentUser, employeeLookup, historyUseCase);

        // Employee asks with a query centerId for another center. It must be ignored.
        var result = await controller.GetEmployeeRequestHistory(employeeId, Guid.NewGuid(), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(history, ok.Value);
        historyUseCase.Verify(
            x => x.GetEmployeeHistoryAsync(employeeId, ownCenterId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Employee_CannotSeeAnotherEmployeesHistory()
    {
        var userId = Guid.NewGuid();
        var ownEmployeeId = Guid.NewGuid();
        var otherEmployeeId = Guid.NewGuid();
        var ownCenterId = Guid.NewGuid();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(x => x.UserId).Returns(userId);
        currentUser.Setup(x => x.IsInRole("SystemAdmin")).Returns(false);
        currentUser.Setup(x => x.IsInRole("CenterManager")).Returns(false);

        var employeeLookup = new Mock<IEmployeeLookupService>();
        employeeLookup
            .Setup(x => x.GetEmployeeDetailsByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ownEmployeeId, ownCenterId));

        var historyUseCase = new Mock<IGetDeviceReplacementRequestHistoryUseCase>();
        var controller = CreateController(currentUser, employeeLookup, historyUseCase);

        var result = await controller.GetEmployeeRequestHistory(otherEmployeeId, ownCenterId, CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
        historyUseCase.Verify(
            x => x.GetEmployeeHistoryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Manager_SeesOnlyOwnCenter_QueryCenterIdIsIgnored()
    {
        var managerId = Guid.NewGuid();
        var managerCenterId = Guid.NewGuid();
        var otherCenterId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var history = new List<DeviceReplacementRequestDto>();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(x => x.UserId).Returns(managerId);
        currentUser.SetupGet(x => x.OrganizationId).Returns(managerCenterId);
        currentUser.Setup(x => x.IsInRole("SystemAdmin")).Returns(false);
        currentUser.Setup(x => x.IsInRole("CenterManager")).Returns(true);

        var employeeLookup = new Mock<IEmployeeLookupService>();
        var historyUseCase = new Mock<IGetDeviceReplacementRequestHistoryUseCase>();
        historyUseCase
            .Setup(x => x.GetEmployeeHistoryAsync(employeeId, managerCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(history);

        var controller = CreateController(currentUser, employeeLookup, historyUseCase);

        // Manager asks for another center in the query string. Only the manager's center is used.
        var result = await controller.GetEmployeeRequestHistory(employeeId, otherCenterId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Same(history, ok.Value);
        historyUseCase.Verify(
            x => x.GetEmployeeHistoryAsync(employeeId, managerCenterId, It.IsAny<CancellationToken>()),
            Times.Once);
        historyUseCase.Verify(
            x => x.GetEmployeeHistoryAsync(employeeId, otherCenterId, It.IsAny<CancellationToken>()),
            Times.Never);
        employeeLookup.Verify(
            x => x.GetEmployeeDetailsByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}