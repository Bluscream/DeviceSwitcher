using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DeviceSwitcher.Common.Extensions;
using DeviceSwitcher.Common.Models;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace DeviceSwitcher.Common.Services;

/// <summary>
/// Base service for enumerating devices using Nefarius.Utilities.DeviceManagement
/// </summary>
public abstract class BaseDeviceEnumerator
{
    protected static readonly Regex VidPidRegex = new(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);

    /// <summary>
    /// Enumerates devices filtered by device class GUID
    /// </summary>
    protected List<DeviceInfo> EnumerateDevicesByClass(Guid classGuid, Func<string, string?, string?, bool>? additionalFilter = null)
    {
        var devices = new List<DeviceInfo>();

        try
        {
            // Use SetupAPI to enumerate devices by class GUID
            // Use DIGCF_PRESENT to get present devices, not DIGCF_DEVICEINTERFACE (which is for interfaces, not device instances)
            var deviceInfoSet = SetupApiInterop.SetupDiGetClassDevs(
                ref classGuid,
                IntPtr.Zero,
                IntPtr.Zero,
                SetupApiInterop.DIGCF_PRESENT);

            if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
            {
#if DEBUG
                var error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                System.Diagnostics.Debug.WriteLine($"[BaseDeviceEnumerator] SetupDiGetClassDevs failed for GUID {classGuid}, error: {error}");
#endif
                return devices;
            }

            try
            {
                var deviceInfoData = new SetupApiInterop.SP_DEVINFO_DATA
                {
                    cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(SetupApiInterop.SP_DEVINFO_DATA))
                };

                int memberIndex = 0;
                int totalEnumerated = 0;
                while (true)
                {
                    var result = SetupApiInterop.SetupDiEnumDeviceInfo(deviceInfoSet, memberIndex++, ref deviceInfoData);
                    if (!result)
                    {
                        var error = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                        if (error == SetupApiInterop.ERROR_NO_MORE_ITEMS)
                        {
#if DEBUG
                            System.Diagnostics.Debug.WriteLine($"[BaseDeviceEnumerator] Enumerated {totalEnumerated} devices for GUID {classGuid}");
#endif
                            break;
                        }
#if DEBUG
                        System.Diagnostics.Debug.WriteLine($"[BaseDeviceEnumerator] SetupDiEnumDeviceInfo failed at index {memberIndex - 1}, error: {error}");
#endif
                        break;
                    }
                    totalEnumerated++;

                    // Get instance ID
                    string instanceId = GetDeviceInstanceId(deviceInfoSet, deviceInfoData);
                    if (string.IsNullOrEmpty(instanceId))
                    {
                        continue;
                    }

                    try
                    {
                        // Use PnPDevice to get device properties
                        PnPDevice? device;
                        try
                        {
                            device = PnPDevice.GetDeviceByInstanceId(instanceId, DeviceLocationFlags.Normal);
                        }
                        catch (Nefarius.Utilities.DeviceManagement.Exceptions.PnPDeviceNotFoundException)
                        {
                            continue; // Device not found, skip it
                        }

                        // Get friendly name
                        string? friendlyName = null;
                        try
                        {
                            friendlyName = device.GetProperty<string>(DevicePropertyKey.Device_FriendlyName);
                            if (string.IsNullOrEmpty(friendlyName))
                            {
                                friendlyName = device.GetProperty<string>(DevicePropertyKey.Device_DeviceDesc);
                            }
                        }
                        catch
                        {
                            // Ignore
                        }

                        // Get hardware ID
                        string? hardwareId = null;
                        try
                        {
                            hardwareId = device.GetProperty<string[]>(DevicePropertyKey.Device_HardwareIds)?.FirstOrDefault();
                        }
                        catch
                        {
                            // Ignore
                        }

                        // Apply additional filter if provided
                        if (additionalFilter != null && !additionalFilter(instanceId, friendlyName, hardwareId))
                        {
                            continue;
                        }

                        bool isEnabled = true;
                        try
                        {
                            // Check DevNodeStatus - bit 12 (0x800) indicates disabled
                            var status = device.GetProperty<uint>(DevicePropertyKey.Device_DevNodeStatus);
                            isEnabled = (status & 0x00000800) == 0; // Not disabled
                        }
                        catch
                        {
                            isEnabled = true; // Assume enabled if we can't check
                        }

                        var deviceInfo = new DeviceInfo
                        {
                            InstanceId = instanceId,
                            Name = friendlyName ?? "Unknown Device",
                            Description = friendlyName ?? "Unknown Device",
                            IsEnabled = isEnabled
                        };

                        devices.Add(deviceInfo);
#if DEBUG
                        System.Diagnostics.Debug.WriteLine($"[BaseDeviceEnumerator] Added device: {friendlyName} ({instanceId})");
#endif
                    }
                    catch (Nefarius.Utilities.DeviceManagement.Exceptions.PnPDeviceNotFoundException)
                    {
#if DEBUG
                        System.Diagnostics.Debug.WriteLine($"[BaseDeviceEnumerator] PnPDevice not found for: {instanceId}");
#endif
                        continue;
                    }
                    catch
                    {
#if DEBUG
                        System.Diagnostics.Debug.WriteLine($"[BaseDeviceEnumerator] Exception processing device {instanceId}");
#endif
                        continue;
                    }
                }
            }
            finally
            {
                SetupApiInterop.SetupDiDestroyDeviceInfoList(deviceInfoSet);
            }
        }
        catch
        {
            // Return empty list on error
        }

        return devices;
    }

    /// <summary>
    /// Gets the device instance ID using SetupAPI
    /// </summary>
    private string GetDeviceInstanceId(IntPtr deviceInfoSet, SetupApiInterop.SP_DEVINFO_DATA deviceInfoData)
    {
        int requiredSize = 0;
        SetupApiInterop.SetupDiGetDeviceInstanceId(
            deviceInfoSet,
            ref deviceInfoData,
            new System.Text.StringBuilder(0),
            0,
            out requiredSize);

        if (requiredSize == 0)
            return string.Empty;

        var buffer = new System.Text.StringBuilder(requiredSize);
        if (SetupApiInterop.SetupDiGetDeviceInstanceId(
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

/// <summary>
/// SetupAPI interop for device enumeration
/// </summary>
public static class SetupApiInterop
{
    public const int DIGCF_PRESENT = 0x00000002;
    public const int DIGCF_DEVICEINTERFACE = 0x00000010;
    public const int DIGCF_ALLCLASSES = 0x00000004;
    public const int ERROR_NO_MORE_ITEMS = 259;

    [System.Runtime.InteropServices.DllImport("setupapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto, SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevs(
        ref Guid classGuid,
        IntPtr enumerator,
        IntPtr hwndParent,
        int flags);

    [System.Runtime.InteropServices.DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [System.Runtime.InteropServices.DllImport("setupapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto, SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInfo(
        IntPtr deviceInfoSet,
        int memberIndex,
        ref SP_DEVINFO_DATA deviceInfoData);

    [System.Runtime.InteropServices.DllImport("setupapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto, SetLastError = true)]
    public static extern bool SetupDiGetDeviceInstanceId(
        IntPtr deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        System.Text.StringBuilder instanceId,
        int instanceIdSize,
        out int requiredSize);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct SP_DEVINFO_DATA
    {
        public int cbSize;
        public Guid classGuid;
        public uint devInst;
        public IntPtr reserved;
    }
}
