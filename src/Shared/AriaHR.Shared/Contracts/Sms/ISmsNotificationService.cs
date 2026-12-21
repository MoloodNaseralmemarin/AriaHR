namespace AriaHR.Shared.Contracts.Sms;

/// <summary>
/// Provider-independent SMS delivery contract.
/// </summary>
public interface ISmsNotificationService
{
    Task<SmsDeliveryResult> SendAsync(
        string phoneNumber,
        string message,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);
}

public sealed record SmsDeliveryResult(
    bool Success,
    string? ProviderReferenceId,
    string? Error,
    DateTime AttemptedAtUtc);