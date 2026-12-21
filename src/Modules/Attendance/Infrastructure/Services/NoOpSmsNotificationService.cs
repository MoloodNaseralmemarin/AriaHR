using AriaHR.Shared.Contracts.Sms;
using Microsoft.Extensions.Logging;

namespace AriaHR.Modules.Attendance.Infrastructure.Services;

/// <summary>
/// Default SMS provider used when no real provider is configured.
/// Does not claim real delivery.
/// </summary>
public sealed class NoOpSmsNotificationService : ISmsNotificationService
{
    private readonly ILogger<NoOpSmsNotificationService>? _logger;
    public NoOpSmsNotificationService(ILogger<NoOpSmsNotificationService>? logger = null) => _logger = logger;

    public Task<SmsDeliveryResult> SendAsync(string phoneNumber, string message, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        _logger?.LogWarning("SMS provider not configured. Message to {Phone} suppressed.", phoneNumber);
        return Task.FromResult(new SmsDeliveryResult(false, null, "SMS provider not configured.", DateTime.UtcNow));
    }
}