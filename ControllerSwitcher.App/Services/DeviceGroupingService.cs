using System;
using System.Collections.Generic;
using System.Linq;
using DeviceSwitcher.Common.Models;
using DeviceSwitcher.Common.Services;
using ControllerSwitcher.App.Models;

namespace ControllerSwitcher.App.Services;

/// <summary>
/// Service for grouping devices by VID/PID and identifying main vs composite devices
/// </summary>
public class DeviceGroupingService : BaseDeviceGroupingService<Models.ControllerDevice>
{
    /// <summary>
    /// Selects the main device from a group of devices
    /// </summary>
    protected override DeviceInfo? SelectMainDevice(List<DeviceInfo> group)
    {
        // Priority order for main device selection:
        // 1. Device with actual controller name (not "USB Input Device" or "USB Composite Device")
        // 2. USB device with MI_00 (main interface) that has controller name
        // 3. USB device without MI (main USB device) that has controller name
        // 4. HID device with controller name
        // 5. USB device with MI_00 (even if generic name)
        // 6. USB device without MI (even if generic name)
        // 7. HID device without MI
        // 8. First device in group
        
        // Exclude generic names
        var genericNames = new[] { "USB Input Device", "USB Composite Device", "HID-compliant device" };
        bool IsGenericName(string name) => genericNames.Any(g => name.Equals(g, StringComparison.OrdinalIgnoreCase));
        
        // 1. Device with actual controller name (highest priority)
        var mainDevice = group.FirstOrDefault(d =>
            !IsGenericName(d.Name) &&
            (d.Name.Contains("controller", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("joystick", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("gamepad", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("xbox", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("playstation", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("dualshock", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("dualsense", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("nintendo", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("switch", StringComparison.OrdinalIgnoreCase)) &&
            !d.Name.Contains("mouse", StringComparison.OrdinalIgnoreCase) &&
            !d.Name.Contains("keyboard", StringComparison.OrdinalIgnoreCase));

        // 2. USB device with MI_00 that has controller name
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                d.InstanceId.Contains("&MI_00", StringComparison.OrdinalIgnoreCase) &&
                !IsGenericName(d.Name) &&
                (d.Name.Contains("controller", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("xbox", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("playstation", StringComparison.OrdinalIgnoreCase)));
        }

        // 3. USB device without MI that has controller name
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                !d.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase) &&
                !IsGenericName(d.Name) &&
                (d.Name.Contains("controller", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("xbox", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("playstation", StringComparison.OrdinalIgnoreCase)));
        }

        // 4. HID device with controller name
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase) &&
                !IsGenericName(d.Name) &&
                (d.Name.Contains("controller", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("xbox", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("playstation", StringComparison.OrdinalIgnoreCase)) &&
                !d.Name.Contains("mouse", StringComparison.OrdinalIgnoreCase) &&
                !d.Name.Contains("keyboard", StringComparison.OrdinalIgnoreCase));
        }

        // 5. USB device with MI_00 (even if generic name)
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                d.InstanceId.Contains("&MI_00", StringComparison.OrdinalIgnoreCase));
        }

        // 6. USB device without MI (even if generic name, but prefer non-generic)
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                !d.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase) &&
                !IsGenericName(d.Name));
        }

        // 7. USB device without MI (fallback to generic if needed)
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                !d.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase));
        }

        // 8. HID device without MI
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase) &&
                !d.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase));
        }

        // 9. If still no main device, use the first one
        if (mainDevice == null)
        {
            mainDevice = group[0];
        }

        return mainDevice;
    }
}
