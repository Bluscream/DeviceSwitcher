using System;
using System.Collections.Generic;
using DeviceSwitcher.Common.Models;
using DeviceSwitcher.Common.Services;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace ControllerSwitcher.App.Services;

/// <summary>
/// Service for enumerating controller devices using Nefarius.Utilities.DeviceManagement
/// </summary>
public class DeviceEnumerator : BaseDeviceEnumerator
{
    /// <summary>
    /// Enumerates all controller devices connected to the system
    /// </summary>
    public List<DeviceInfo> EnumerateControllerDevices()
    {
        var devices = new List<DeviceInfo>();
        
        // Enumerate HID devices (many controllers are HID)
        // HID device class GUID: {745a17a0-74d3-11d0-b6fe-00a0c90f57da}
        var hidDevices = EnumerateDevicesByClass(Guid.Parse("{745a17a0-74d3-11d0-b6fe-00a0c90f57da}"), IsControllerDevice);
        devices.AddRange(hidDevices);
        
        // Enumerate Xbox Composite devices
        // Xbox Composite device class GUID: {05f5cfe2-4733-4950-a6bb-07aad01a3a84}
        var xboxDevices = EnumerateDevicesByClass(Guid.Parse("{05f5cfe2-4733-4950-a6bb-07aad01a3a84}"));
        devices.AddRange(xboxDevices);
        
        return devices;
    }

    /// <summary>
    /// Determines if a device is a controller based on its properties
    /// </summary>
    private bool IsControllerDevice(string instanceId, string? friendlyName, string? hardwareId)
    {
        if (string.IsNullOrEmpty(instanceId))
            return false;

        // Must have a valid VID/PID (not generic)
        var hasVidPid = VidPidRegex.IsMatch(instanceId);
        if (!hasVidPid)
            return false;

        var lowerName = friendlyName?.ToLowerInvariant() ?? "";

        // Exclude mice and keyboards
        if (lowerName.Contains("mouse", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("keyboard", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Include game controllers, joysticks, etc.
        if (lowerName.Contains("controller", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("joystick", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("gamepad", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("xbox", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("playstation", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("dualshock", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("dualsense", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("nintendo", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("switch", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("pro controller", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }
}
