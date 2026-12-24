using System.Collections.Generic;

namespace AriaHR.Modules.Identity.Application.DTOs;

/// <summary>
/// Employee's own trusted devices, organized by lifecycle status.
/// </summary>
public class MyTrustedDevicesResponse
{
    private List<TrustedDeviceDto> _devices = new();
    public List<TrustedDeviceDto> Devices
    {
        get => _devices;
        set => _devices = value ?? new();
    }

    // Alias for clients expecting a different root property.
    public List<TrustedDeviceDto> MyDevices
    {
        get => _devices;
        set => _devices = value ?? new();
    }

    public List<TrustedDeviceDto> TrustedDevices
    {
        get => _devices;
        set => _devices = value ?? new();
    }

    public List<TrustedDeviceDto> Items
    {
        get => _devices;
        set => _devices = value ?? new();
    }

    private TrustedDeviceDto? _currentDevice;
    public TrustedDeviceDto? CurrentDevice
    {
        get => _currentDevice;
        set => _currentDevice = value;
    }

    public TrustedDeviceDto? CurrentActiveDevice
    {
        get => _currentDevice;
        set => _currentDevice = value;
    }

    public TrustedDeviceDto? Current
    {
        get => _currentDevice;
        set => _currentDevice = value;
    }

    private List<TrustedDeviceDto> _otherActiveDevices = new();
    public List<TrustedDeviceDto> OtherActiveDevices
    {
        get => _otherActiveDevices;
        set => _otherActiveDevices = value ?? new();
    }

    public List<TrustedDeviceDto> OtherActiveTrustedDevices
    {
        get => _otherActiveDevices;
        set => _otherActiveDevices = value ?? new();
    }

    public List<TrustedDeviceDto> OtherDevices
    {
        get => _otherActiveDevices;
        set => _otherActiveDevices = value ?? new();
    }

    public List<TrustedDeviceDto> ActiveDevices
    {
        get => _otherActiveDevices;
        set => _otherActiveDevices = value ?? new();
    }

    private List<TrustedDeviceDto> _pendingDevices = new();
    public List<TrustedDeviceDto> PendingDevices
    {
        get => _pendingDevices;
        set => _pendingDevices = value ?? new();
    }

    public List<TrustedDeviceDto> PendingApprovalDevices
    {
        get => _pendingDevices;
        set => _pendingDevices = value ?? new();
    }

    public List<TrustedDeviceDto> Pending
    {
        get => _pendingDevices;
        set => _pendingDevices = value ?? new();
    }

    private List<TrustedDeviceDto> _revokedDevices = new();
    public List<TrustedDeviceDto> RevokedDevices
    {
        get => _revokedDevices;
        set => _revokedDevices = value ?? new();
    }

    public List<TrustedDeviceDto> RevokedTrustedDevices
    {
        get => _revokedDevices;
        set => _revokedDevices = value ?? new();
    }

    public List<TrustedDeviceDto> Revoked
    {
        get => _revokedDevices;
        set => _revokedDevices = value ?? new();
    }
}
