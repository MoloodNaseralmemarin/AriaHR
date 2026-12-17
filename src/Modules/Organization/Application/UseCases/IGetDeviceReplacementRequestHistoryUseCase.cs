using System.Collections.Generic;
using AriaHR.Modules.Organization.Application.DTOs;
using System.Threading.Tasks;

namespace AriaHR.Modules.Organization.Application.UseCases;

public interface IGetDeviceReplacementRequestHistoryUseCase
{
    Task<IReadOnlyList<DeviceReplacementRequestDto>> GetPendingRequestsAsync(
        Guid centerId,
        CancellationToken cancellationToken = default);

    Task<DeviceReplacementRequestDto?> GetPendingRequestAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default);

    Task<DeviceReplacementRequestDto?> GetRequestDetailsAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeviceReplacementRequestDto>> GetEmployeeHistoryAsync(
        Guid employeeId,
        Guid centerId,
        CancellationToken cancellationToken = default);
}