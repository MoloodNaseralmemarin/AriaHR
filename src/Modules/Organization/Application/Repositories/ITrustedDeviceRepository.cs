using AriaHR.Modules.Organization.Domain.Entities;
using System.Threading.Tasks;

namespace AriaHR.Modules.Organization.Application.Repositories;

/// <summary>
/// Repository interface for TrustedDevice operations.
/// </summary>
public interface ITrustedDeviceRepository
{
    Task<TrustedDevice?> GetActiveDeviceByEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<TrustedDevice> AddAsync(TrustedDevice device, CancellationToken cancellationToken = default);
    Task<TrustedDevice> UpdateAsync(TrustedDevice device, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes the current active device and activates the new one in a single transaction.
    /// </summary>
    Task<TrustedDevice> ReplaceActiveDeviceAsync(Guid employeeId, string newDeviceId, CancellationToken cancellationToken = default);
}