using AriaHR.Modules.Identity.Domain.Entities;
using AriaHR.Modules.Identity.Infrastructure.Persistence;
using AriaHR.Modules.Identity.Infrastructure.Services;
using AriaHR.Modules.Organization.Application.Repositories;
using AriaHR.Modules.Organization.Domain.Entities;
using AriaHR.Modules.Organization.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AriaHR.Modules.Organization.Infrastructure.Repositories;

/// <summary>
/// Implementation of IDeviceReplacementRequestRepository using Entity Framework Core.
/// </summary>
public class DeviceReplacementRequestRepository : IDeviceReplacementRequestRepository
{
    private readonly OrganizationDbContext _dbContext;
    private readonly IdentityDbContext? _identityDbContext;

    public DeviceReplacementRequestRepository(OrganizationDbContext dbContext)
        : this(dbContext, null)
    {
    }

    public DeviceReplacementRequestRepository(OrganizationDbContext dbContext, IdentityDbContext? identityDbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _identityDbContext = identityDbContext;
    }

    public async Task<DeviceReplacementRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<DeviceReplacementRequest>> GetPendingByCenterAsync(Guid centerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .Where(x => x.OrganizationId == centerId && x.Status == DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<DeviceReplacementRequest?> GetPendingByEmployeeAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .FirstOrDefaultAsync(x => x.EmployeeId == employeeId && x.Status == DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending, cancellationToken);
    }

    public async Task<IReadOnlyList<DeviceReplacementRequest>> GetHistoryByEmployeeAsync(Guid employeeId, Guid centerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.DeviceReplacementRequests
            .Where(x => x.EmployeeId == employeeId && x.OrganizationId == centerId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(DeviceReplacementRequest request, CancellationToken cancellationToken = default)
    {
        await _dbContext.DeviceReplacementRequests.AddAsync(request, cancellationToken);
    }

    public async Task UpdateAsync(DeviceReplacementRequest request, CancellationToken cancellationToken = default)
    {
        _dbContext.DeviceReplacementRequests.Update(request);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<DeviceReplacementRequest?> ApproveAsync(
        Guid requestId,
        string newDeviceId,
        Guid managerId,
        CancellationToken cancellationToken = default)
    {
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction = null;
        if (_dbContext.Database.IsRelational())
        {
            await _dbContext.Database.OpenConnectionAsync(cancellationToken);
            transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            if (_identityDbContext != null)
            {
                _identityDbContext.Database.SetDbConnection(_dbContext.Database.GetDbConnection());
                _identityDbContext.Database.UseTransaction(transaction!.GetDbTransaction());
            }
        }

        try
        {
            var request = await _dbContext.DeviceReplacementRequests
                .FirstOrDefaultAsync(x => x.Id == requestId, cancellationToken);

            if (request == null)
            {
                return null;
            }

            if (request.Status != DeviceReplacementRequest.DeviceReplacementRequestStatus.Pending)
            {
                throw new InvalidOperationException("این درخواست قبلاً پردازش شده است و قابل تصویب نیست.");
            }

            var nowUtc = DateTime.UtcNow;

            // Revoke the old active trusted device in Organization module (history row stays).
            var activeDevice = await _dbContext.TrustedDevices
                .FirstOrDefaultAsync(x => x.EmployeeId == request.EmployeeId && x.RevokedAtUtc == null, cancellationToken);

            if (activeDevice == null)
            {
                throw new InvalidOperationException("برای این کارمند دستگاه ثبت‌شده فعالی وجود ندارد.");
            }

            activeDevice.RevokedAtUtc = nowUtc;

            // Activate the new trusted device in Organization module.
            var newDevice = new AriaHR.Modules.Organization.Domain.Entities.TrustedDevice
            {
                Id = Guid.NewGuid(),
                EmployeeId = request.EmployeeId,
                DeviceId = newDeviceId,
                RegisteredAtUtc = nowUtc
            };

            await _dbContext.TrustedDevices.AddAsync(newDevice, cancellationToken);

            // Update the authoritative Identity trusted device (cryptographic) when available.
            if (_identityDbContext != null)
            {
                var identityActive = await _identityDbContext.TrustedDevices
                    .FirstOrDefaultAsync(x => !x.IsDeleted && x.EmployeeId == request.EmployeeId && x.Status == "Active", cancellationToken);

                // Resolve UserId correctly.
                Guid identityUserId = Guid.Empty;
                if (identityActive != null && identityActive.UserId != Guid.Empty)
                {
                    identityUserId = identityActive.UserId;
                }
                else
                {
                    var employee = await _dbContext.Employees.FirstOrDefaultAsync(e => e.Id == request.EmployeeId, cancellationToken);
                    if (employee != null && employee.UserId != Guid.Empty)
                    {
                        identityUserId = employee.UserId;
                    }
                }

                if (identityUserId == Guid.Empty)
                {
                    throw new InvalidOperationException("شناسه کاربر دستگاه جدید نامعتبر است.");
                }

                if (identityActive != null)
                {
                    identityActive.Status = "Replaced";
                    identityActive.RevokedAtUtc = nowUtc;
                    identityActive.RevokedByUserId = managerId;
                    identityActive.RevocationReason = "Replaced by approved device replacement request";
                    identityActive.ReplacedAtUtc = nowUtc;
                    identityActive.ReplacedByUserId = managerId;
                    identityActive.ReplacementReason = request.ReplacementReason;
                    identityActive.UpdatedAtUtc = nowUtc;
                    identityActive.UpdatedByUserId = managerId;
                    _identityDbContext.TrustedDevices.Update(identityActive);
                }

                string platformValue = string.IsNullOrWhiteSpace(request.NewDevicePlatform)
                    ? "unknown"
                    : request.NewDevicePlatform.Trim();
                if (platformValue.Length > 20) platformValue = platformValue[..20];

                string? publicKey = request.NewDevicePublicKey;
                string keyAlgorithm = string.IsNullOrWhiteSpace(request.NewDeviceKeyAlgorithm) ? string.Empty : request.NewDeviceKeyAlgorithm.Trim().ToUpperInvariant();

                if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(keyAlgorithm))
                {
                    throw new InvalidOperationException("کلید عمومی و الگوریتم دستگاه جدید الزامی است.");
                }

                var verifier = new DeviceSignatureVerifier();
                if (!verifier.IsValidPublicKey(publicKey, keyAlgorithm))
                {
                    throw new InvalidOperationException("کلید عمومی یا الگوریتم دستگاه جدید نامعتبر است.");
                }

                string thumbprint = string.IsNullOrWhiteSpace(request.NewDevicePublicKeyThumbprint)
                    ? verifier.ComputeThumbprint(publicKey)
                    : request.NewDevicePublicKeyThumbprint!;

                var identityDevice = new AriaHR.Modules.Identity.Domain.Entities.TrustedDevice
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = request.OrganizationId,
                    EmployeeId = request.EmployeeId,
                    UserId = identityUserId,
                    Platform = platformValue,
                    DeviceName = request.NewDeviceName,
                    PublicKey = publicKey ?? string.Empty,
                    KeyAlgorithm = keyAlgorithm,
                    PublicKeyThumbprint = thumbprint,
                    DeviceIdentifierHash = request.NewDeviceIdentifierHash,
                    Status = "Active",
                    ActivatedAtUtc = nowUtc,
                    ActivatedByUserId = managerId,
                    CreatedAtUtc = nowUtc,
                    CreatedByUserId = managerId
                };

                await _identityDbContext.TrustedDevices.AddAsync(identityDevice, cancellationToken);

                // Preserve device history in Identity module.
                var history = new AriaHR.Modules.Identity.Domain.Entities.TrustedDeviceHistory
                {
                    Id = Guid.NewGuid(),
                    TrustedDeviceId = identityDevice.Id,
                    TrustedDevice = identityDevice,
                    OrganizationId = request.OrganizationId,
                    EmployeeId = request.EmployeeId,
                    EventType = "Replaced",
                    FromStatus = identityActive == null ? null : "Active",
                    ToStatus = "Active",
                    ActorRole = "CenterManager",
                    Reason = request.ReplacementReason,
                    CreatedAtUtc = nowUtc,
                    CreatedByUserId = managerId
                };
                await _identityDbContext.TrustedDeviceHistories.AddAsync(history, cancellationToken);
            }

            // Mark the request as Approved.
            request.Status = DeviceReplacementRequest.DeviceReplacementRequestStatus.Approved;
            request.NewDeviceId = newDeviceId;
            request.ApprovedByUserId = managerId;
            request.ApprovedAtUtc = nowUtc;

            await _dbContext.SaveChangesAsync(cancellationToken);

            if (_identityDbContext != null)
            {
                await _identityDbContext.SaveChangesAsync(cancellationToken);
            }

            if (transaction != null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return request;
        }
        catch
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
        finally
        {
            if (transaction != null)
            {
                _identityDbContext?.Database.UseTransaction(null);
                await transaction.DisposeAsync();
            }
        }
    }
}
