using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DeviceSwitcher.Common.Models;

namespace DeviceSwitcher.Common.Services;

/// <summary>
/// Base service for grouping devices by VID/PID and identifying main vs composite devices
/// </summary>
public abstract class BaseDeviceGroupingService<TDevice> where TDevice : BaseDevice, new()
{
    protected static readonly Regex VidPidRegex = new(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);

    /// <summary>
    /// Groups raw device information into device objects, identifying main devices and composites
    /// </summary>
    public List<TDevice> GroupDevices(List<DeviceInfo> rawDevices)
    {
        // Filter out virtual/generic devices first
        var filteredDevices = FilterVirtualDevices(rawDevices);

        var grouped = new Dictionary<string, List<DeviceInfo>>();

        // Group devices by VID_PID
        foreach (var device in filteredDevices)
        {
            var vidPid = ExtractVidPid(device.InstanceId);
            if (vidPid == null)
            {
                continue;
            }

            if (!grouped.ContainsKey(vidPid))
            {
                grouped[vidPid] = new List<DeviceInfo>();
            }

            grouped[vidPid].Add(device);
        }

        var result = new List<TDevice>();

        foreach (var group in grouped.Values)
        {
            var mainDevice = SelectMainDevice(group);
            if (mainDevice == null)
            {
                continue;
            }

            // Extract VID/PID from main device
            var vidPidMatch = VidPidRegex.Match(mainDevice.InstanceId);
            if (!vidPidMatch.Success)
            {
                continue;
            }

            var device = new TDevice
            {
                InstanceId = mainDevice.InstanceId,
                Name = mainDevice.Name,
                Description = mainDevice.Description,
                IsEnabled = mainDevice.IsEnabled,
                VendorId = vidPidMatch.Groups[1].Value,
                ProductId = vidPidMatch.Groups[2].Value
            };

            // Add composite devices (everything except the main device)
            device.CompositeDevices = group
                .Where(d => d.InstanceId != mainDevice.InstanceId)
                .Select(d => new DeviceInfo
                {
                    InstanceId = d.InstanceId,
                    Name = d.Name,
                    Description = d.Description,
                    IsEnabled = d.IsEnabled
                })
                .ToList();

            result.Add(device);
        }

        return result;
    }

    /// <summary>
    /// Selects the main device from a group of devices
    /// </summary>
    protected abstract DeviceInfo? SelectMainDevice(List<DeviceInfo> group);

    /// <summary>
    /// Extracts VID_PID key from InstanceId
    /// </summary>
    protected string? ExtractVidPid(string instanceId)
    {
        var match = VidPidRegex.Match(instanceId);
        if (match.Success)
        {
            return $"{match.Groups[1].Value}_{match.Groups[2].Value}";
        }
        return null;
    }

    /// <summary>
    /// Filters out virtual/generic devices that shouldn't be shown
    /// </summary>
    protected virtual List<DeviceInfo> FilterVirtualDevices(List<DeviceInfo> devices)
    {
        var filtered = new List<DeviceInfo>();

        foreach (var device in devices)
        {
            // Skip devices without valid VID/PID
            if (!VidPidRegex.IsMatch(device.InstanceId))
                continue;

            filtered.Add(device);
        }

        return filtered;
    }
}
