using System;
using System.Collections.Generic;
using System.Linq;
using DeviceSwitcher.Common.Models;
using DeviceSwitcher.Common.Services;
using MouseSwitcher.App.Models;

namespace MouseSwitcher.App.Services;

/// <summary>
/// Service for grouping devices by VID/PID and identifying main vs composite devices
/// </summary>
public class DeviceGroupingService : BaseDeviceGroupingService<Models.MouseDevice>
{
    /// <summary>
    /// Selects the main device from a group of devices
    /// </summary>
    protected override DeviceInfo? SelectMainDevice(List<DeviceInfo> group)
    {
        // Priority order for main device selection:
        // 1. Device with actual mouse name (not "USB Input Device" or "USB Composite Device")
        // 2. USB device with MI_00 (main interface) that has mouse name
        // 3. USB device without MI (main USB device) that has mouse name
        // 4. HID device with mouse name (not keyboard functions, media keys, etc.)
        // 5. USB device with MI_00 (even if generic name)
        // 6. USB device without MI (even if generic name)
        // 7. HID device without MI
        // 8. First device in group
        
        // Exclude generic names
        var genericNames = new[] { "USB Input Device", "USB Composite Device", "HID-compliant device" };
        bool IsGenericName(string name) => genericNames.Any(g => name.Equals(g, StringComparison.OrdinalIgnoreCase));
        
        // 1. Device with actual mouse name (highest priority)
        var mainDevice = group.FirstOrDefault(d =>
            !IsGenericName(d.Name) &&
            (d.Name.Contains("mouse", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("rival", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("prodigy", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("tecknet", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("heated", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("steelseries", StringComparison.OrdinalIgnoreCase) ||
             d.Name.Contains("logitech", StringComparison.OrdinalIgnoreCase)) &&
            !d.Name.Contains("keyboard", StringComparison.OrdinalIgnoreCase) &&
            !d.Name.Contains("media keys", StringComparison.OrdinalIgnoreCase) &&
            !d.Name.Contains("keyboard functions", StringComparison.OrdinalIgnoreCase));

        // 2. USB device with MI_00 that has mouse name
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                d.InstanceId.Contains("&MI_00", StringComparison.OrdinalIgnoreCase) &&
                !IsGenericName(d.Name) &&
                (d.Name.Contains("mouse", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("rival", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("prodigy", StringComparison.OrdinalIgnoreCase)));
        }

        // 3. USB device without MI that has mouse name
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                !d.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase) &&
                !IsGenericName(d.Name) &&
                (d.Name.Contains("mouse", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("rival", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("prodigy", StringComparison.OrdinalIgnoreCase)));
        }

        // 4. HID device with mouse name
        if (mainDevice == null)
        {
            mainDevice = group.FirstOrDefault(d =>
                d.InstanceId.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase) &&
                !IsGenericName(d.Name) &&
                (d.Name.Contains("mouse", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("rival", StringComparison.OrdinalIgnoreCase) ||
                 d.Name.Contains("prodigy", StringComparison.OrdinalIgnoreCase)) &&
                !d.Name.Contains("keyboard", StringComparison.OrdinalIgnoreCase) &&
                !d.Name.Contains("media keys", StringComparison.OrdinalIgnoreCase) &&
                !d.Name.Contains("keyboard functions", StringComparison.OrdinalIgnoreCase));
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

    /// <summary>
    /// Filters out virtual/generic devices that shouldn't be shown
    /// </summary>
    protected override List<DeviceInfo> FilterVirtualDevices(List<DeviceInfo> devices)
    {
        var filtered = new List<DeviceInfo>();

        foreach (var device in devices)
        {
            // Skip devices without valid VID/PID
            if (!VidPidRegex.IsMatch(device.InstanceId))
                continue;

            // Skip generic "HID-compliant mouse" entries that are likely virtual
            var nameLower = device.Name.ToLowerInvariant();
            var descLower = device.Description.ToLowerInvariant();
            
            if ((nameLower.Contains("hid-compliant mouse", StringComparison.OrdinalIgnoreCase) ||
                 nameLower.Contains("hid compliant mouse", StringComparison.OrdinalIgnoreCase) ||
                 descLower.Contains("hid-compliant mouse", StringComparison.OrdinalIgnoreCase) ||
                 descLower.Contains("hid compliant mouse", StringComparison.OrdinalIgnoreCase)) &&
                !nameLower.Contains("gaming", StringComparison.OrdinalIgnoreCase) &&
                !nameLower.Contains("wireless", StringComparison.OrdinalIgnoreCase) &&
                !nameLower.Contains("rgb", StringComparison.OrdinalIgnoreCase) &&
                !nameLower.Contains("prodigy", StringComparison.OrdinalIgnoreCase) &&
                !nameLower.Contains("rival", StringComparison.OrdinalIgnoreCase) &&
                !nameLower.Contains("steelseries", StringComparison.OrdinalIgnoreCase) &&
                !nameLower.Contains("tecknet", StringComparison.OrdinalIgnoreCase) &&
                !nameLower.Contains("heated", StringComparison.OrdinalIgnoreCase))
            {
                // Check if the name contains VID/PID - if not, it's likely generic
                if (!VidPidRegex.IsMatch(device.Name) && !VidPidRegex.IsMatch(device.Description))
                {
                    // This looks like a generic virtual device, skip it
                    continue;
                }
            }

            filtered.Add(device);
        }

        return filtered;
    }
}
