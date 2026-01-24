using System;
using System.Collections.Generic;
using System.Linq;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace DeviceSwitcher.Common.Extensions;

/// <summary>
/// Extension methods for PnPDevice to filter by device class GUID
/// </summary>
public static class PnPDeviceExtensions
{
    /// <summary>
    /// Gets all mouse devices using the Mouse device class GUID
    /// </summary>
    public static List<PnPDevice> GetMouseDevices(DeviceLocationFlags flags = DeviceLocationFlags.Normal)
    {
        // Mouse device class GUID: {4d36e96f-e325-11ce-bfc1-08002be10318}
        return GetDevicesByClass(Guid.Parse("{4d36e96f-e325-11ce-bfc1-08002be10318}"), flags);
    }

    /// <summary>
    /// Gets all keyboard devices using the Keyboard device class GUID
    /// </summary>
    public static List<PnPDevice> GetKeyboardDevices(DeviceLocationFlags flags = DeviceLocationFlags.Normal)
    {
        // Keyboard device class GUID: {4d36e96b-e325-11ce-bfc1-08002be10318}
        return GetDevicesByClass(Guid.Parse("{4d36e96b-e325-11ce-bfc1-08002be10318}"), flags);
    }

    /// <summary>
    /// Gets all controller devices (HIDClass and XboxComposite)
    /// </summary>
    public static List<PnPDevice> GetControllerDevices(DeviceLocationFlags flags = DeviceLocationFlags.Normal)
    {
        var devices = new List<PnPDevice>();
        
        // Get HID devices (many controllers are HID)
        var hidDevices = GetDevicesByClass(DeviceClassIds.HumanInterfaceDevices, flags);
        
        // Filter HID devices that are likely controllers (not mice/keyboards)
        foreach (var device in hidDevices)
        {
            try
            {
                var friendlyName = device.GetProperty<string>(DevicePropertyKey.Device_FriendlyName) ?? "";
                var lowerName = friendlyName.ToLowerInvariant();
                
                // Exclude mice and keyboards
                if (lowerName.Contains("mouse", StringComparison.OrdinalIgnoreCase) ||
                    lowerName.Contains("keyboard", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                
                // Include game controllers, joysticks, etc.
                if (lowerName.Contains("controller", StringComparison.OrdinalIgnoreCase) ||
                    lowerName.Contains("joystick", StringComparison.OrdinalIgnoreCase) ||
                    lowerName.Contains("gamepad", StringComparison.OrdinalIgnoreCase) ||
                    lowerName.Contains("xbox", StringComparison.OrdinalIgnoreCase) ||
                    lowerName.Contains("playstation", StringComparison.OrdinalIgnoreCase) ||
                    lowerName.Contains("dualshock", StringComparison.OrdinalIgnoreCase) ||
                    lowerName.Contains("dualsense", StringComparison.OrdinalIgnoreCase))
                {
                    devices.Add(device);
                }
            }
            catch
            {
                // Skip devices we can't query
                continue;
            }
        }
        
        // Get Xbox Composite devices
        // Xbox Composite device class GUID: {05f5cfe2-4733-4950-a6bb-07aad01a3a84}
        var xboxDevices = GetDevicesByClass(Guid.Parse("{05f5cfe2-4733-4950-a6bb-07aad01a3a84}"), flags);
        devices.AddRange(xboxDevices);
        
        return devices;
    }

    /// <summary>
    /// Gets all devices filtered by device class GUID
    /// </summary>
    /// <param name="classGuid">The device class GUID to filter by</param>
    /// <param name="flags">Device location flags</param>
    /// <returns>List of PnPDevice instances matching the class GUID</returns>
    public static List<PnPDevice> GetDevicesByClass(Guid classGuid, DeviceLocationFlags flags = DeviceLocationFlags.Normal)
    {
        var devices = new List<PnPDevice>();
        
        // Use SetupAPI to enumerate devices by class GUID
        var deviceInfoSet = Services.SetupApiInterop.SetupDiGetClassDevs(
            ref classGuid,
            IntPtr.Zero,
            IntPtr.Zero,
            Services.SetupApiInterop.DIGCF_PRESENT | Services.SetupApiInterop.DIGCF_DEVICEINTERFACE);

        if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
        {
            return devices;
        }

        try
        {
            var deviceInfoData = new Services.SetupApiInterop.SP_DEVINFO_DATA
            {
                cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Services.SetupApiInterop.SP_DEVINFO_DATA))
            };

            int memberIndex = 0;
            while (true)
            {
                var result = Services.SetupApiInterop.SetupDiEnumDeviceInfo(deviceInfoSet, memberIndex++, ref deviceInfoData);
                if (!result)
                {
                    var error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                    if (error == Services.SetupApiInterop.ERROR_NO_MORE_ITEMS)
                    {
                        break;
                    }
                    break;
                }

                // Get instance ID
                string instanceId = GetDeviceInstanceId(deviceInfoSet, deviceInfoData);
                if (!string.IsNullOrEmpty(instanceId))
                {
                    try
                    {
                        var device = PnPDevice.GetDeviceByInstanceId(instanceId, flags);
                        devices.Add(device);
                    }
                    catch (Nefarius.Utilities.DeviceManagement.Exceptions.PnPDeviceNotFoundException)
                    {
                        // Device not found, skip it
                        continue;
                    }
                }
            }
        }
        finally
        {
            Services.SetupApiInterop.SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }

        return devices;
    }

    private static string GetDeviceInstanceId(IntPtr deviceInfoSet, Services.SetupApiInterop.SP_DEVINFO_DATA deviceInfoData)
    {
        int requiredSize = 0;
        Services.SetupApiInterop.SetupDiGetDeviceInstanceId(
            deviceInfoSet,
            ref deviceInfoData,
            new System.Text.StringBuilder(0),
            0,
            out requiredSize);

        if (requiredSize == 0)
            return string.Empty;

        var buffer = new System.Text.StringBuilder(requiredSize);
        if (Services.SetupApiInterop.SetupDiGetDeviceInstanceId(
            deviceInfoSet,
            ref deviceInfoData,
            buffer,
            buffer.Capacity,
            out _))
        {
            return buffer.ToString();
        }

        return string.Empty;
    }
}
