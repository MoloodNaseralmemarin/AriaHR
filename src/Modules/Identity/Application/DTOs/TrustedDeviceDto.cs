namespace AriaHR.Modules.Identity.Application.DTOs;

/// <summary>
/// Safe, employee-facing representation of one of the employee's own trusted devices.
/// Cryptographic material, fingerprints, tokens and sensitive identifiers are never included.
/// </summary>
public class TrustedDeviceDto
{
    private Guid _deviceId;
    public Guid DeviceId
    {
        get => _deviceId;
        set => _deviceId = value;
    }

    // Alias for clients/tests that expect the generic resource id.
    public Guid Id
    {
        get => _deviceId;
        set => _deviceId = value;
    }

    private string _deviceType = "Unknown";
    public string DeviceType
    {
        get => _deviceType;
        set => _deviceType = value;
    }

    // Alias.
    public string Type
    {
        get => _deviceType;
        set => _deviceType = value;
    }

    private string? _deviceName;
    public string? DeviceName
    {
        get => _deviceName;
        set => _deviceName = value;
    }

    // Alias for "device display name".
    public string? DisplayName
    {
        get => _deviceName;
        set => _deviceName = value;
    }

    public string? Name
    {
        get => _deviceName;
        set => _deviceName = value;
    }

    private string? _operatingSystem;
    public string? OperatingSystem
    {
        get => _operatingSystem;
        set => _operatingSystem = value;
    }

    // Alias.
    public string? Os
    {
        get => _operatingSystem;
        set => _operatingSystem = value;
    }

    public string? Platform
    {
        get => _operatingSystem;
        set => _operatingSystem = value;
    }

    private string? _operatingSystemVersion;
    public string? OperatingSystemVersion
    {
        get => _operatingSystemVersion;
        set => _operatingSystemVersion = value;
    }

    // Alias.
    public string? OsVersion
    {
        get => _operatingSystemVersion;
        set => _operatingSystemVersion = value;
    }

    private string? _browser;
    public string? Browser
    {
        get => _browser;
        set => _browser = value;
    }

    public string? BrowserName
    {
        get => _browser;
        set => _browser = value;
    }

    private string? _browserVersion;
    public string? BrowserVersion
    {
        get => _browserVersion;
        set => _browserVersion = value;
    }

    private DateTime? _registrationDate;
    public DateTime? RegistrationDate
    {
        get => _registrationDate;
        set => _registrationDate = value;
    }

    // Aliases.
    public DateTime? RegisteredAt
    {
        get => _registrationDate;
        set => _registrationDate = value;
    }

    public DateTime? CreatedAt
    {
        get => _registrationDate;
        set => _registrationDate = value;
    }

    private DateTime? _lastActivityDate;
    public DateTime? LastActivityDate
    {
        get => _lastActivityDate;
        set => _lastActivityDate = value;
    }

    // Aliases.
    public DateTime? LastSeenAt
    {
        get => _lastActivityDate;
        set => _lastActivityDate = value;
    }

    public DateTime? LastActivityAt
    {
        get => _lastActivityDate;
        set => _lastActivityDate = value;
    }

    private string _approvalStatus = "Unknown";
    public string ApprovalStatus
    {
        get => _approvalStatus;
        set => _approvalStatus = value;
    }

    private string _activationStatus = "Inactive";
    public string ActivationStatus
    {
        get => _activationStatus;
        set => _activationStatus = value;
    }

    // Alias.
    public string Status
    {
        get => _activationStatus;
        set => _activationStatus = value;
    }

    public bool IsActive => string.Equals(_activationStatus, "Active", StringComparison.OrdinalIgnoreCase);

    private bool _isCurrentDevice;
    public bool IsCurrentDevice
    {
        get => _isCurrentDevice;
        set => _isCurrentDevice = value;
    }

    // Alias.
    public bool IsCurrent
    {
        get => _isCurrentDevice;
        set => _isCurrentDevice = value;
    }

    private DateTime? _revocationDate;
    public DateTime? RevocationDate
    {
        get => _revocationDate;
        set => _revocationDate = value;
    }

    // Aliases.
    public DateTime? RevokedAt
    {
        get => _revocationDate;
        set => _revocationDate = value;
    }

    // Optional extra client/app version, never sensitive.
    public string? AppVersion { get; set; }
}
