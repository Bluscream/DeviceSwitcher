using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DeviceSwitcher.Common.Models;
using DeviceSwitcher.Common.Services;
using MouseSwitcher.App.Models;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace MouseSwitcher.App.Services;

/// <summary>
/// Service for enumerating HID mouse devices using Nefarius.Utilities.DeviceManagement
/// </summary>
public class DeviceEnumerator : BaseDeviceEnumerator
{
    // List of known phantom/non-existent devices to exclude by name
    private static readonly HashSet<string> ExcludedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "g503",
        "g502", // Common phantom device
        "g pro", // Might be confused with G305
    };
    
    // List of known phantom/non-existent devices to exclude by VID/PID
    private static readonly HashSet<string> ExcludedVidPids = new(StringComparer.OrdinalIgnoreCase)
    {
        "046D_C336", // Logitech G503 phantom (shows up as G305 but is actually G503)
    };
    
    // List of known mouse VID/PID combinations (even if name doesn't contain "mouse")
    private static readonly HashSet<string> KnownMouseVidPids = new(StringComparer.OrdinalIgnoreCase)
    {
        "1038_184C", // SteelSeries Rival 3
        "046D_C084", // Logitech G203 Prodigy
        "145F_01C1", // Tecknet Wireless 2.4Ghz Mouse
        "30FA_0400", // Heated Gaming RGB Mouse
    };

    /// <summary>
    /// Enumerates all mouse devices connected to the system
    /// </summary>
    public List<DeviceInfo> EnumerateMouseDevices()
    {
        // Use the base class to enumerate devices by Mouse class GUID
        // Mouse device class GUID: {4d36e96f-e325-11ce-bfc1-08002be10318}
        return EnumerateDevicesByClass(Guid.Parse("{4d36e96f-e325-11ce-bfc1-08002be10318}"), IsMouseDevice);
    }

    /// <summary>
    /// Determines if a device is a mouse based on its properties
    /// </summary>
    private bool IsMouseDevice(string instanceId, string? friendlyName, string? hardwareId)
    {
        if (string.IsNullOrEmpty(instanceId))
            return false;

        // Must have a valid VID/PID (not generic)
        var hasVidPid = VidPidRegex.IsMatch(instanceId);
        if (!hasVidPid)
            return false;

        var lowerName = friendlyName?.ToLowerInvariant() ?? "";
        var lowerInstanceId = instanceId.ToLowerInvariant();
        var lowerHwId = hardwareId?.ToLowerInvariant() ?? "";

        // Extract VID/PID for filtering
        var vidPidMatch = VidPidRegex.Match(instanceId);
        string? vidPid = null;
        if (vidPidMatch.Success)
        {
            vidPid = $"{vidPidMatch.Groups[1].Value}_{vidPidMatch.Groups[2].Value}";
        }

        // STRICT FILTERING: Exclude known phantom/non-existent devices by VID/PID first
        if (!string.IsNullOrEmpty(vidPid) && ExcludedVidPids.Contains(vidPid))
        {
            return false;
        }

        // STRICT FILTERING: Exclude known phantom/non-existent devices by name
        foreach (var excludedName in ExcludedDeviceNames)
        {
            if (lowerName.Contains(excludedName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        
        // SPECIAL CASE: Include known mouse VID/PIDs even if name doesn't contain "mouse"
        // This handles cases like SteelSeries Rival 3 which shows up as "USB Input Device"
        if (!string.IsNullOrEmpty(vidPid) && KnownMouseVidPids.Contains(vidPid))
        {
            // But exclude if it's clearly not a mouse (keyboard functions, media keys, etc.)
            if (!lowerName.Contains("keyboard", StringComparison.OrdinalIgnoreCase) &&
                !lowerName.Contains("media keys", StringComparison.OrdinalIgnoreCase) &&
                !lowerName.Contains("keyboard functions", StringComparison.OrdinalIgnoreCase) &&
                !lowerName.Contains("consumer control", StringComparison.OrdinalIgnoreCase) &&
                !lowerName.Contains("vendor-defined", StringComparison.OrdinalIgnoreCase) &&
                !lowerName.Contains("system controller", StringComparison.OrdinalIgnoreCase))
            {
                // For USB devices with known mouse VID/PID, only include MI_00 (main interface) or devices without MI
                // Exclude MI_01, MI_02, etc. which are composite functions
                if (lowerInstanceId.StartsWith("usb\\", StringComparison.OrdinalIgnoreCase))
                {
                    // Include if it has no MI (main USB device) or MI_00 (main interface)
                    if (!lowerInstanceId.Contains("&mi_", StringComparison.OrdinalIgnoreCase) ||
                        lowerInstanceId.Contains("&mi_00", StringComparison.OrdinalIgnoreCase))
                    {
                        // Exclude LAMPARRAY and other non-mouse functions
                        if (!lowerInstanceId.Contains("&lamparray", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
                // For HID devices with known mouse VID/PID, include main interfaces (MI_00 or no MI)
                // Exclude composite functions (COL02, COL03, etc.) which are keyboard/media keys
                else if (lowerInstanceId.StartsWith("hid\\", StringComparison.OrdinalIgnoreCase))
                {
                    // Include if it's MI_00 (main interface) or has no MI
                    // Exclude if it has COL02+ (composite functions like keyboard/media keys)
                    if (!lowerInstanceId.Contains("&mi_", StringComparison.OrdinalIgnoreCase) ||
                        lowerInstanceId.Contains("&mi_00", StringComparison.OrdinalIgnoreCase))
                    {
                        // Also exclude COL02+ which are composite functions
                        if (!lowerInstanceId.Contains("&col02", StringComparison.OrdinalIgnoreCase) &&
                            !lowerInstanceId.Contains("&col03", StringComparison.OrdinalIgnoreCase) &&
                            !lowerInstanceId.Contains("&col04", StringComparison.OrdinalIgnoreCase) &&
                            !lowerInstanceId.Contains("&col05", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        // STRICT FILTERING: Only match devices that explicitly contain "mouse" in their name
        // This excludes keyboards, consumer control devices, vendor-defined devices, etc.
        
        // Check friendly name first - must contain "mouse" (case-insensitive)
        bool nameContainsMouse = lowerName.Contains("mouse", StringComparison.OrdinalIgnoreCase);
        
        // Exclude obvious non-mouse devices
        if (lowerName.Contains("keyboard", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("consumer control", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("vendor-defined", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("system controller", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("media keys", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("virtual", StringComparison.OrdinalIgnoreCase) ||
            lowerName.Contains("keyboard functions", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Must have "mouse" in the name OR be a USB device with mouse-like patterns
        if (nameContainsMouse)
        {
            // Additional check: exclude generic "HID-compliant mouse" that might be virtual
            if (lowerName.Contains("hid-compliant mouse", StringComparison.OrdinalIgnoreCase) ||
                lowerName.Contains("hid compliant mouse", StringComparison.OrdinalIgnoreCase))
            {
                // Only include if it has a specific brand/model name or VID/PID in the name
                // Generic ones are often virtual devices
                if (!VidPidRegex.IsMatch(friendlyName ?? "") && 
                    !lowerName.Contains("gaming", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("wireless", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("rgb", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("prodigy", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("rival", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("steelseries", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("tecknet", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("heated", StringComparison.OrdinalIgnoreCase) &&
                    !lowerName.Contains("logitech", StringComparison.OrdinalIgnoreCase))
                {
                    // This is likely a generic virtual device
                    return false;
                }
            }
            
            return true;
        }

        // For USB devices, check if instance ID suggests it's a mouse
        // USB devices often don't have "mouse" in the HID interface name, but the USB device itself does
        if (lowerInstanceId.StartsWith("usb\\", StringComparison.OrdinalIgnoreCase))
        {
            // USB devices: check hardware ID or instance ID for mouse indicators
            if (lowerHwId.Contains("mouse", StringComparison.OrdinalIgnoreCase) ||
                lowerInstanceId.Contains("mouse", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
