using System;
using System.Collections.Generic;
using System.Security.Principal;
using DeviceSwitcher.Common.Models;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace DeviceSwitcher.Common.Services;

/// <summary>
/// Base service for enabling and disabling devices using Nefarius.Utilities.DeviceManagement
/// </summary>
public abstract class BaseDeviceManager<TDevice> where TDevice : BaseDevice
{
    /// <summary>
    /// Checks if the application is running with administrator privileges
    /// </summary>
    protected static bool IsRunningAsAdmin()
    {
        try
        {
            WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Enables a device and its composite devices
    /// </summary>
    public bool EnableDevice(TDevice device)
    {
        return SetDeviceState(device, true);
    }

    /// <summary>
    /// Enables a device and its composite devices, returning error details
    /// </summary>
    public DeviceOperationResult EnableDeviceWithErrors(TDevice device)
    {
        return SetDeviceStateWithErrors(device, true);
    }

    /// <summary>
    /// Disables a device and its composite devices
    /// </summary>
    public bool DisableDevice(TDevice device)
    {
        return SetDeviceState(device, false);
    }

    /// <summary>
    /// Disables a device and its composite devices, returning error details
    /// </summary>
    public DeviceOperationResult DisableDeviceWithErrors(TDevice device)
    {
        return SetDeviceStateWithErrors(device, false);
    }

    /// <summary>
    /// Result of a device operation
    /// </summary>
    public class DeviceOperationResult
    {
        public bool Success { get; set; }
        public List<string> Errors { get; set; } = new();

        public string GetErrorMessage()
        {
            return string.Join("\n", Errors);
        }
    }

    /// <summary>
    /// Disables all devices except the specified one
    /// </summary>
    public DeviceOperationResult DisableAllExcept(TDevice enabledDevice, List<TDevice> allDevices)
    {
        var result = new DeviceOperationResult { Success = true };

        foreach (var device in allDevices)
        {
            if (device.InstanceId != enabledDevice.InstanceId)
            {
                var disableResult = DisableDeviceWithErrors(device);
                if (!disableResult.Success)
                {
                    result.Success = false;
                    result.Errors.AddRange(disableResult.Errors);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Sets the state of a device (enabled/disabled)
    /// </summary>
    private bool SetDeviceState(TDevice device, bool enable)
    {
        var result = SetDeviceStateWithErrors(device, enable);
        return result.Success;
    }

    /// <summary>
    /// Sets the state of a device (enabled/disabled) with error details
    /// </summary>
    private DeviceOperationResult SetDeviceStateWithErrors(TDevice device, bool enable)
    {
        var result = new DeviceOperationResult { Success = true };

        // Check admin privileges
        if (!IsRunningAsAdmin())
        {
            // Warning logged but continue
        }

        // For disabling, try to disable parent USB device first (more reliable)
        if (!enable)
        {
            // Find parent USB device in composite devices
            var parentUsbDevice = device.CompositeDevices.FirstOrDefault(c =>
                c.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                !c.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase));

            if (parentUsbDevice != null)
            {
                var parentResult = SetDeviceStateByInstanceIdWithError(parentUsbDevice.InstanceId, false);
                if (parentResult.Success)
                {
                    // Parent disabled, skip individual interfaces
                    return result;
                }
                else
                {
                    result.Success = false;
                    result.Errors.AddRange(parentResult.Errors);
                }
            }
        }

        // Disable/enable main device
        var mainResult = SetDeviceStateByInstanceIdWithError(device.InstanceId, enable);
        if (!mainResult.Success)
        {
            result.Success = false;
            result.Errors.AddRange(mainResult.Errors);
        }

        // Disable/enable composite devices (skip parent USB if we already disabled it)
        foreach (var composite in device.CompositeDevices)
        {
            // Skip parent USB device if we already disabled it
            if (!enable && composite.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) &&
                !composite.InstanceId.Contains("&MI_", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var compositeResult = SetDeviceStateByInstanceIdWithError(composite.InstanceId, enable);
            if (!compositeResult.Success)
            {
                result.Success = false;
                result.Errors.AddRange(compositeResult.Errors);
            }
        }

        return result;
    }

    /// <summary>
    /// Sets the state of a device by its instance ID using Nefarius library, returning error details
    /// </summary>
    private DeviceOperationResult SetDeviceStateByInstanceIdWithError(string instanceId, bool enable)
    {
        var result = new DeviceOperationResult { Success = true };

        try
        {
            // Get device by instance ID - try Normal first, then Phantom if disabled
            PnPDevice device;
            try
            {
                device = PnPDevice.GetDeviceByInstanceId(instanceId, DeviceLocationFlags.Normal);
            }
            catch (Nefarius.Utilities.DeviceManagement.Exceptions.PnPDeviceNotFoundException)
            {
                // If device is disabled, it might be in Phantom location
                try
                {
                    device = PnPDevice.GetDeviceByInstanceId(instanceId, DeviceLocationFlags.Phantom);
                }
                catch (Nefarius.Utilities.DeviceManagement.Exceptions.PnPDeviceNotFoundException)
                {
                    var errorMsg = $"Device not found: {instanceId}";
                    result.Success = false;
                    result.Errors.Add(errorMsg);
                    return result;
                }
            }

            if (enable)
            {
                device.Enable();
            }
            else
            {
                device.Disable();
            }

            return result;
        }
        catch (Nefarius.Utilities.DeviceManagement.Exceptions.ConfigManagerException ex)
        {
            var errorMsg = $"Failed to {(enable ? "enable" : "disable")} device {instanceId}: {ex.Message}";
            result.Success = false;
            result.Errors.Add(errorMsg);
            return result;
        }
        catch (Exception ex)
        {
            var errorMsg = $"Failed to {(enable ? "enable" : "disable")} device {instanceId}: {ex.Message}";
            result.Success = false;
            result.Errors.Add(errorMsg);
            return result;
        }
    }
}
