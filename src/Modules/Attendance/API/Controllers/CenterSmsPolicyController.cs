using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Application.UseCases;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AriaHR.Modules.Attendance.API.Controllers;

[ApiController]
[Route("api/attendance/centers/{centerId}/sms-policy")]
[Authorize]
public class CenterSmsPolicyController : ControllerBase
{
    private readonly IGetCenterSmsPolicyUseCase _getUseCase;
    private readonly IUpdateCenterSmsPolicyUseCase _updateUseCase;

    public CenterSmsPolicyController(IGetCenterSmsPolicyUseCase getUseCase, IUpdateCenterSmsPolicyUseCase updateUseCase)
    {
        _getUseCase = getUseCase;
        _updateUseCase = updateUseCase;
    }

    [HttpGet]
    [Authorize(Policy = "CenterManagerPolicy")]
    public async Task<IActionResult> Get(Guid centerId, [FromQuery] Guid? organizationId, CancellationToken cancellationToken)
    {
        var result = await _getUseCase.ExecuteAsync(organizationId ?? Guid.Empty, centerId, cancellationToken);
        return Ok(result);
    }

    [HttpPut]
    [Authorize(Policy = "SystemAdminPolicy")]
    public async Task<IActionResult> Update(Guid centerId, [FromQuery] Guid? organizationId, [FromBody] UpdateCenterSmsPolicyRequest request, CancellationToken cancellationToken)
    {
        var result = await _updateUseCase.ExecuteAsync(organizationId ?? Guid.Empty, centerId, request, cancellationToken);
        return Ok(result);
    }
}