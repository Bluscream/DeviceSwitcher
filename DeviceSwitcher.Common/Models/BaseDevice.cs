using System.Collections.Generic;

namespace DeviceSwitcher.Common.Models;

/// <summary>
/// Base class for device types (Mouse, Controller, Keyboard, etc.)
/// </summary>
public abstract class BaseDevice
{
    /// <summary>
    /// The instance ID of the device (e.g., USB\VID_046D&PID_C084\...)
    /// </summary>
    public string InstanceId { get; set; } = string.Empty;

    /// <summary>
    /// Friendly name of the device (e.g., "G203 Prodigy Gaming Mouse")
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of the device
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Whether the device is currently enabled
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// List of composite devices associated with this device (keyboard functions, media keys, etc.)
    /// </summary>
    public List<DeviceInfo> CompositeDevices { get; set; } = new();

    /// <summary>
    /// Vendor ID extracted from InstanceId
    /// </summary>
    public string? VendorId { get; set; }

    /// <summary>
    /// Product ID extracted from InstanceId
    /// </summary>
    public string? ProductId { get; set; }

    /// <summary>
    /// Key used for grouping devices (VID_PID)
    /// </summary>
    public string GroupKey => $"{VendorId}_{ProductId}";

    /// <summary>
    /// Display name for the tray menu
    /// </summary>
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Description : Name;
}
