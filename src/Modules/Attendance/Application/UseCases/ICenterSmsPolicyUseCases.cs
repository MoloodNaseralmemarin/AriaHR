using AriaHR.Modules.Attendance.Application.DTOs;
using AriaHR.Modules.Attendance.Domain.Entities;

namespace AriaHR.Modules.Attendance.Application.UseCases;

public interface IGetCenterSmsPolicyUseCase
{
    Task<CenterSmsPolicyDto> ExecuteAsync(Guid organizationId, Guid centerId, CancellationToken cancellationToken = default);
}

public interface IUpdateCenterSmsPolicyUseCase
{
    Task<CenterSmsPolicyDto> ExecuteAsync(Guid organizationId, Guid centerId, UpdateCenterSmsPolicyRequest request, CancellationToken cancellationToken = default);
}