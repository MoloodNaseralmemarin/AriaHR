namespace AriaHR.Modules.Identity.Application.DTOs;

/// <summary>
/// Request to verify an OTP code. Device fields are optional and are used to bind a trusted device on first login.
/// </summary>
public record VerifyOtpRequest(
    string PhoneNumber,
    string Code,
    string? DeviceId = null,
    string? DeviceInfo = null,
    string? DeviceName = null,
    string? Platform = null,
    string? PublicKey = null,
    string? KeyAlgorithm = null);