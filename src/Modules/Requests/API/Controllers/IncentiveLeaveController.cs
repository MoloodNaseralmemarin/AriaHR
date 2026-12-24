using AriaHR.Modules.Requests.Application.DTOs;
using AriaHR.Modules.Requests.Application.UseCases.ApproveIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.CancelIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveEntitlement;
using AriaHR.Modules.Requests.Application.UseCases.CreateIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.DeactivateIncentiveLeaveEntitlement;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveBalance;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlementById;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveEntitlements;
using AriaHR.Modules.Requests.Application.UseCases.GetIncentiveLeaveUsages;
using AriaHR.Modules.Requests.Application.UseCases.RejectIncentiveLeaveUsage;
using AriaHR.Modules.Requests.Application.UseCases.UpdateIncentiveLeaveEntitlement;
using AriaHR.Shared.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Requests.API.Controllers;

[ApiController]
[Route("api/requests/incentive-leave")]
[Authorize]
public class IncentiveLeaveController : ControllerBase
{
    private readonly ICreateIncentiveLeaveEntitlementUseCase _createEntitlement;
    private readonly IUpdateIncentiveLeaveEntitlementUseCase _updateEntitlement;
    private readonly IDeactivateIncentiveLeaveEntitlementUseCase _deactivateEntitlement;
    private readonly IGetIncentiveLeaveEntitlementByIdUseCase _getEntitlementById;
    private readonly IGetIncentiveLeaveEntitlementsUseCase _getEntitlements;
    private readonly ICreateIncentiveLeaveUsageUseCase _createUsage;
    private readonly IApproveIncentiveLeaveUsageUseCase _approveUsage;
    private readonly IRejectIncentiveLeaveUsageUseCase _rejectUsage;
    private readonly ICancelIncentiveLeaveUsageUseCase _cancelUsage;
    private readonly IGetIncentiveLeaveUsagesUseCase _getUsages;
    private readonly IGetIncentiveLeaveBalanceUseCase _getBalance;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeLookupService _employeeLookupService;

    public IncentiveLeaveController(
        ICreateIncentiveLeaveEntitlementUseCase createEntitlement,
        IUpdateIncentiveLeaveEntitlementUseCase updateEntitlement,
        IDeactivateIncentiveLeaveEntitlementUseCase deactivateEntitlement,
        IGetIncentiveLeaveEntitlementByIdUseCase getEntitlementById,
        IGetIncentiveLeaveEntitlementsUseCase getEntitlements,
        ICreateIncentiveLeaveUsageUseCase createUsage,
        IApproveIncentiveLeaveUsageUseCase approveUsage,
        IRejectIncentiveLeaveUsageUseCase rejectUsage,
        ICancelIncentiveLeaveUsageUseCase cancelUsage,
        IGetIncentiveLeaveUsagesUseCase getUsages,
        IGetIncentiveLeaveBalanceUseCase getBalance,
        ICurrentUserService currentUserService,
        IEmployeeLookupService employeeLookupService)
    {
        _createEntitlement = createEntitlement;
        _updateEntitlement = updateEntitlement;
        _deactivateEntitlement = deactivateEntitlement;
        _getEntitlementById = getEntitlementById;
        _getEntitlements = getEntitlements;
        _createUsage = createUsage;
        _approveUsage = approveUsage;
        _rejectUsage = rejectUsage;
        _cancelUsage = cancelUsage;
        _getUsages = getUsages;
        _getBalance = getBalance;
        _currentUserService = currentUserService;
        _employeeLookupService = employeeLookupService;
    }

    private Guid UserId => _currentUserService.UserId;
    private Guid OrgId => _currentUserService.OrganizationId ?? Guid.Empty;
    private bool IsSystemAdmin => _currentUserService.IsInRole("SystemAdmin");
    private bool IsCenterManager => _currentUserService.IsInRole("CenterManager");
    private bool IsEmployee => _currentUserService.IsInRole("Employee");

    private Task<(Guid EmployeeId, Guid OrganizationId)?> GetEmployeeContextAsync(CancellationToken ct)
        => _employeeLookupService.GetEmployeeDetailsByUserIdAsync(UserId, ct);

    [HttpPost("entitlements")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    public async Task<IActionResult> CreateEntitlement([FromBody] CreateIncentiveLeaveEntitlementRequest request, CancellationToken ct)
    {
        if (request == null) return BadRequest();
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var result = await _createEntitlement.ExecuteAsync(request, UserId, OrgId, IsSystemAdmin, ct);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpGet("entitlements")]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    public async Task<IActionResult> GetEntitlements([FromQuery] Guid? employeeId, [FromQuery] Guid? organizationId, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var organizationScope = OrgId;
            if (IsEmployee)
            {
                var employee = await GetEmployeeContextAsync(ct);
                if (!employee.HasValue) return Forbid();
                if (employeeId.HasValue && employeeId.Value != employee.Value.EmployeeId) return Forbid();

                employeeId = employee.Value.EmployeeId;
                organizationId = employee.Value.OrganizationId;
                organizationScope = employee.Value.OrganizationId;
            }

            var result = await _getEntitlements.ExecuteAsync(employeeId, organizationId, organizationScope, IsSystemAdmin, ct);
            return Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpGet("entitlements/{id:guid}")]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    public async Task<IActionResult> GetEntitlementById(Guid id, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var organizationScope = OrgId;
            Guid? employeeScope = null;
            if (IsEmployee)
            {
                var employee = await GetEmployeeContextAsync(ct);
                if (!employee.HasValue) return Forbid();
                organizationScope = employee.Value.OrganizationId;
                employeeScope = employee.Value.EmployeeId;
            }

            var result = await _getEntitlementById.ExecuteAsync(id, organizationScope, IsSystemAdmin, ct);
            if (result == null || (employeeScope.HasValue && result.EmployeeId != employeeScope.Value))
                return NotFound();

            return Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPut("entitlements/{id:guid}")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    public async Task<IActionResult> UpdateEntitlement(Guid id, [FromBody] UpdateIncentiveLeaveEntitlementRequest request, CancellationToken ct)
    {
        if (request == null) return BadRequest();
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var result = await _updateEntitlement.ExecuteAsync(id, request, UserId, OrgId, IsSystemAdmin, ct);
            return Ok(result);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpPatch("entitlements/{id:guid}/deactivate")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    public async Task<IActionResult> DeactivateEntitlement(Guid id, [FromBody] DeactivateIncentiveLeaveEntitlementRequest? request, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var reason = request?.Reason;
            if (string.IsNullOrWhiteSpace(reason)) reason = "Deactivated";
            var result = await _deactivateEntitlement.ExecuteAsync(id, reason!, UserId, OrgId, IsSystemAdmin, ct);
            return Ok(result);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("usages")]
    [Authorize(Roles = "Employee")]
    public async Task<IActionResult> CreateUsage([FromBody] CreateIncentiveLeaveUsageRequest request, CancellationToken ct)
    {
        if (request == null) return BadRequest();
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var result = await _createUsage.ExecuteAsync(request, UserId, ct);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpGet("usages")]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    public async Task<IActionResult> GetUsages([FromQuery] Guid? employeeId, [FromQuery] Guid? entitlementId, [FromQuery] Guid? organizationId, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var organizationScope = OrgId;
            Guid? employeeScope = null;
            if (IsEmployee)
            {
                var employee = await GetEmployeeContextAsync(ct);
                if (!employee.HasValue) return Forbid();
                if (employeeId.HasValue && employeeId.Value != employee.Value.EmployeeId) return Forbid();

                employeeId = employee.Value.EmployeeId;
                organizationId = employee.Value.OrganizationId;
                organizationScope = employee.Value.OrganizationId;
                employeeScope = employee.Value.EmployeeId;
            }

            var result = await _getUsages.ExecuteAsync(employeeId, entitlementId, organizationId, organizationScope, IsSystemAdmin, ct);
            if (employeeScope.HasValue)
                result = result.Where(item => item.EmployeeId == employeeScope.Value).ToList();

            return Ok(result);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("usages/{id:guid}/approve")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    public async Task<IActionResult> ApproveUsage(Guid id, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var result = await _approveUsage.ExecuteAsync(id, UserId, OrgId, IsSystemAdmin, ct);
            return Ok(result);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpPost("usages/{id:guid}/reject")]
    [Authorize(Roles = "CenterManager,SystemAdmin")]
    public async Task<IActionResult> RejectUsage(Guid id, [FromBody] RejectIncentiveLeaveUsageRequest? request, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var reason = request?.Reason;
            if (string.IsNullOrWhiteSpace(reason)) reason = "Rejected";
            var result = await _rejectUsage.ExecuteAsync(id, reason!, UserId, OrgId, IsSystemAdmin, ct);
            return Ok(result);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (ArgumentException ex) { return BadRequest(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpDelete("usages/{id:guid}")]
    [Authorize(Roles = "Employee")]
    public async Task<IActionResult> CancelUsage(Guid id, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            await _cancelUsage.ExecuteAsync(id, UserId, ct);
            return NoContent();
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException ex) { return BadRequest(new { detail = ex.Message }); }
    }

    [HttpGet("entitlements/{id:guid}/balance")]
    [Authorize(Roles = "CenterManager,SystemAdmin,Employee")]
    public async Task<IActionResult> GetBalance(Guid id, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();
        try
        {
            var organizationScope = OrgId;
            Guid? employeeScope = null;
            if (IsEmployee)
            {
                var employee = await GetEmployeeContextAsync(ct);
                if (!employee.HasValue) return Forbid();
                organizationScope = employee.Value.OrganizationId;
                employeeScope = employee.Value.EmployeeId;
            }

            var result = await _getBalance.ExecuteAsync(id, UserId, organizationScope, IsSystemAdmin, ct);
            if (employeeScope.HasValue && result.EmployeeId != employeeScope.Value)
                return NotFound();

            return Ok(result);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { detail = ex.Message }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
