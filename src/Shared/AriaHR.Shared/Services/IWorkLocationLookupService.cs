namespace AriaHR.Shared.Services;

public record WorkLocationDetailsDto(
    Guid Id,
    Guid OrganizationId,
    string Name,
    decimal Latitude,
    decimal Longitude,
    decimal AllowedRadiusInMeters,
    bool IsActive,
    bool QrCodeEnabled,
    int QrRotationIntervalMinutes
);

public record QrCodeValidationResultDto(
    bool IsValid,
    string? ErrorCode,
    Guid? QRCodeId,
    Guid? WorkLocationId,
    Guid? OrganizationId,
    string? QrCodeMode,
    string? ErrorMessage
);

public interface IWorkLocationLookupService
{
    Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(Guid workLocationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves the work location used by GPS-only attendance when the client sends no location id:
    /// an active location of the employee's own center, never an inactive or deleted one. Returns null
    /// when the center has no active work location.
    /// </summary>
    Task<WorkLocationDetailsDto?> GetWorkLocationForOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<QrCodeValidationResultDto> ValidateQrCodeAsync(
        string qrCodeToken,
        Guid? expectedOrganizationId = null,
        DateTime? nowUtc = null,
        CancellationToken cancellationToken = default);
}
