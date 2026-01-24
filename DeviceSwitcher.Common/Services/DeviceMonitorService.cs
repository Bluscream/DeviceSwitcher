using System;
using System.Collections.Generic;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace DeviceSwitcher.Common.Services;

/// <summary>
/// Service for monitoring device arrival and removal events
/// </summary>
public class DeviceMonitorService : IDisposable
{
    private DeviceNotificationListener? _listener;
    private readonly List<Guid> _monitoredGuids = new();
    private bool _disposed = false;

    /// <summary>
    /// Event fired when a device arrives
    /// </summary>
    public event Action<DeviceEventArgs>? DeviceArrived;

    /// <summary>
    /// Event fired when a device is removed
    /// </summary>
    public event Action<DeviceEventArgs>? DeviceRemoved;

    /// <summary>
    /// Starts monitoring for device changes
    /// </summary>
    /// <param name="interfaceGuids">List of interface GUIDs to monitor (e.g., HID, XUsbDevice)</param>
    public void StartMonitoring(params Guid[] interfaceGuids)
    {
        if (_listener != null)
        {
            return; // Already started
        }

        _listener = new DeviceNotificationListener();
        
        // Subscribe to events
        _listener.DeviceArrived += OnDeviceArrived;
        _listener.DeviceRemoved += OnDeviceRemoved;

        // Start listening for each GUID
        foreach (var guid in interfaceGuids)
        {
            _listener.StartListen(guid);
            _monitoredGuids.Add(guid);
        }
    }

    /// <summary>
    /// Stops monitoring for device changes
    /// </summary>
    public void StopMonitoring()
    {
        if (_listener != null)
        {
            _listener.DeviceArrived -= OnDeviceArrived;
            _listener.DeviceRemoved -= OnDeviceRemoved;
            
            foreach (var guid in _monitoredGuids)
            {
                _listener.StopListen(guid);
            }
            
            _listener.Dispose();
            _listener = null;
            _monitoredGuids.Clear();
        }
    }

    private void OnDeviceArrived(DeviceEventArgs args)
    {
        DeviceArrived?.Invoke(args);
    }

    private void OnDeviceRemoved(DeviceEventArgs args)
    {
        DeviceRemoved?.Invoke(args);
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            StopMonitoring();
            _disposed = true;
        }
    }
}
