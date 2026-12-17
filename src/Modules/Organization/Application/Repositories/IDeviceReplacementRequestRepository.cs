using AriaHR.Modules.Organization.Domain.Entities;

namespace AriaHR.Modules.Organization.Application.Repositories;

/// <summary>
/// Repository interface for DeviceReplacementRequest operations.
/// </summary>
public interface IDeviceReplacementRequestRepository
{
    Task<DeviceReplacementRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DeviceReplacementRequest>> GetPendingByCenterAsync(Guid centerId, CancellationToken cancellationToken = default);
    Task<DeviceReplacementRequest?> GetPendingByEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DeviceReplacementRequest>> GetHistoryByEmployeeAsync(Guid employeeId, Guid centerId, CancellationToken cancellationToken = default);
    Task AddAsync(DeviceReplacementRequest request, CancellationToken cancellationToken = default);
    Task UpdateAsync(DeviceReplacementRequest request, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Approves a pending request and swaps the trusted device in one database transaction:
    /// revokes the old active device, activates the new device, and marks the request Approved.
    /// Returns the updated request, or null when the request does not exist.
    /// Throws <see cref="InvalidOperationException"/> when the request is no longer pending.
    /// </summary>
    Task<DeviceReplacementRequest?> ApproveAsync(
        Guid requestId,
        string newDeviceId,
        Guid managerId,
        CancellationToken cancellationToken = default);
}