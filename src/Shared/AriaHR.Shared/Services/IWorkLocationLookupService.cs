using AriaHR.Shared.Enums;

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
    int QrRotationIntervalMinutes,
    AttendanceMethod VerificationMode = AttendanceMethod.GpsOnly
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
    /// <summary>
    /// Loads one work location by id, including inactive ones. Callers must authorize the employee against the
    /// returned <see cref="WorkLocationDetailsDto.OrganizationId"/> and reject inactive locations themselves.
    /// </summary>
    Task<WorkLocationDetailsDto?> GetWorkLocationByIdAsync(Guid workLocationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every active work location owned by the center, ordered by creation time. Used to offer the employee a
    /// list of selectable sites; it is never used to pick a location automatically for an attendance request.
    /// </summary>
    Task<IReadOnlyList<WorkLocationDetailsDto>> GetActiveWorkLocationsForOrganizationAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates a QR token: signature, enabled state, mode, expiry and rotation window, and (optionally) the
    /// owning center. The result identifies the work location the token belongs to, so callers can reject a token
    /// that does not match the work location the employee selected.
    /// </summary>
    Task<QrCodeValidationResultDto> ValidateQrCodeAsync(
        string qrCodeToken,
        Guid? expectedOrganizationId = null,
        DateTime? nowUtc = null,
        CancellationToken cancellationToken = default);
}
