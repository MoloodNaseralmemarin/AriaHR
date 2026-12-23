using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AriaHR.Shared.Services;
using AriaHR.Modules.Organization.Application.Repositories;

namespace AriaHR.Modules.Organization.Application.Services;

/// <summary>
/// Implementation of ITrustedDeviceService using Entity Framework Core repositories.
/// </summary>
public class TrustedDeviceService : ITrustedDeviceService
{
    private readonly ITrustedDeviceRepository _deviceRepository;

    public TrustedDeviceService(ITrustedDeviceRepository deviceRepository)
    {
        _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
    }

    public async Task<TrustedDevice?> GetActiveDeviceAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        var device = await _deviceRepository.GetActiveDeviceByEmployeeAsync(employeeId, cancellationToken);
        if (device == null) return null;

        return Map(device);
    }

    public async Task<TrustedDevice> RegisterDeviceAsync(Guid employeeId, string deviceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            throw new ArgumentException("شناسه دستگاه الزامی است.", nameof(deviceId));
        }

        // Check if employee already has an active device
        var existingDevice = await _deviceRepository.GetActiveDeviceByEmployeeAsync(employeeId, cancellationToken);
        if (existingDevice != null)
        {
            throw new InvalidOperationException("این کارمند already دستگاه اعتباری داشته است. برای تغییر دستگاه، درخواست تمدید مرکز مدیر ارسال کنید.");
        }

        var entity = new Domain.Entities.TrustedDevice
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            DeviceId = deviceId,
            RegisteredAtUtc = DateTime.UtcNow
        };

        await _deviceRepository.AddAsync(entity, cancellationToken);
        return Map(entity);
    }

    public async Task<TrustedDevice> RevokeDeviceAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        var device = await _deviceRepository.GetActiveDeviceByEmployeeAsync(employeeId, cancellationToken);
        if (device == null)
        {
            throw new InvalidOperationException("برای این کارمند فعال دستگاه ثبت‌شده موجود نیست.");
        }

        device.RevokedAtUtc = DateTime.UtcNow;
        await _deviceRepository.UpdateAsync(device, cancellationToken);
        return Map(device);
    }

    public async Task<TrustedDevice> ReplaceDeviceAsync(Guid employeeId, string newDeviceId, CancellationToken cancellationToken = default)
    {
        // Device replacement is never performed directly. It requires an employee request and
        // explicit manager approval through the device replacement request workflow.
        throw new InvalidOperationException("تغییر دستگاه مستقیماً مجاز نیست. درخواست جایگزینی دستگاه ثبت و توسط مدیر مرکز تایید شود.");
    }

    public async Task<bool> ValidateDeviceAsync(Guid employeeId, string deviceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        var activeDevice = await _deviceRepository.GetActiveDeviceByEmployeeAsync(employeeId, cancellationToken);
        if (activeDevice == null)
        {
            return false;
        }

        // Constant-time comparison of SHA-256 hashes to prevent timing attacks.
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(activeDevice.DeviceId));
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(deviceId));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static TrustedDevice Map(Domain.Entities.TrustedDevice device)
    {
        return new TrustedDevice
        {
            Id = device.Id,
            EmployeeId = device.EmployeeId,
            DeviceId = device.DeviceId,
            RegisteredAtUtc = device.RegisteredAtUtc,
            RevokedAtUtc = device.RevokedAtUtc
        };
    }
}