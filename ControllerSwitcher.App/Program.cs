using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using ControllerSwitcher.App.Models;
using ControllerSwitcher.App.Services;
using ControllerSwitcher.App.UI;
using ControllerSwitcher.App.Utils;
using DeviceSwitcher.Common.Utils;
using DeviceSwitcher.Common.Services;
using Nefarius.Utilities.DeviceManagement.PnP;

namespace ControllerSwitcher.App;

static class Program
{
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool AllocConsole();

    private static NotifyIcon? _notifyIcon;
    private static ContextMenuStrip? _contextMenu;
    private static DeviceEnumerator? _deviceEnumerator;
    private static DeviceGroupingService? _groupingService;
    private static DeviceManager? _deviceManager;
    private static TrayMenuBuilder? _menuBuilder;
    private static PersistenceService? _persistenceService;
    private static DeviceMonitorService? _deviceMonitor;
    private static List<ControllerDevice> _devices = new();
    private static bool _persistEnabled;
    private static bool _notifyAdded;
    private static bool _notifyRemoved;
    private static System.Threading.SynchronizationContext? _uiContext;

    private static void WriteDebug(string message)
    {
#if DEBUG
        var logMessage = $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
        
        // Always write to console (visible in debug mode)
        Console.WriteLine(logMessage);
        Debug.WriteLine(logMessage);
        
        // Also write to log file
        try
        {
            var logFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControllerSwitcher", "debug.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logFile)!);
            File.AppendAllText(logFile, logMessage + "\r\n");
        }
        catch
        {
            // Ignore file write errors
        }
#endif
    }

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {
        // Add global exception handlers
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += Application_ThreadException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        try
        {
#if DEBUG
            // Allocate console for debug output (works even in WinExe projects)
            AllocConsole();
            Console.Title = "Controller Switcher - Debug Output";
            
            WriteDebug("=== Controller Switcher Debug Output ===");
            WriteDebug($"Running in {(Debugger.IsAttached ? "DEBUG" : "RELEASE")} mode");
            WriteDebug($"Process ID: {Environment.ProcessId}");
            
            // Check admin privileges
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                bool isAdmin = principal.IsInRole(WindowsBuiltInRole.Administrator);
                WriteDebug($"Running as Administrator: {isAdmin}");
                if (!isAdmin)
                {
                    WriteDebug("WARNING: Not running as administrator - device enable/disable operations may fail!");
                }
            }
            catch (Exception ex)
            {
                WriteDebug($"Could not check admin status: {ex.Message}");
            }
            
            WriteDebug("");
#endif

            ApplicationConfiguration.Initialize();

        // Parse command-line arguments
        var options = CommandLineParser.Parse(args);
        _persistEnabled = options.Persist;
        _notifyAdded = options.NotifyAdded;
        _notifyRemoved = options.NotifyRemoved;

        // Initialize services
        _deviceEnumerator = new DeviceEnumerator();
        _groupingService = new DeviceGroupingService();
        _deviceManager = new DeviceManager();
        _menuBuilder = new TrayMenuBuilder();
        _persistenceService = new PersistenceService();

        // Create system tray icon
        var controllerIcon = SystemIconExtractor.GetControllerIcon() ?? SystemIcons.Application;
        _notifyIcon = new NotifyIcon
        {
            Icon = controllerIcon,
            Visible = true,
            Text = "Controller Switcher"
        };

        // Load devices and build menu (wrap in try-catch to prevent startup crash)
        try
        {
            RefreshDevices();
        }
        catch (Exception ex)
        {
            WriteDebug($"Failed to refresh devices on startup: {ex.Message}");
            WriteDebug($"Stack trace: {ex.StackTrace}");
            
            // Show error but don't crash - app can still run
            _notifyIcon!.BalloonTipTitle = "Warning";
            _notifyIcon.BalloonTipText = "Failed to enumerate devices on startup. Right-click to retry.";
            _notifyIcon.ShowBalloonTip(5000);
        }

        // Restore persisted state if enabled
        if (_persistEnabled)
        {
            RestorePersistedState();
        }

        // Start device monitoring
        _deviceMonitor = new DeviceMonitorService();
        _deviceMonitor.DeviceArrived += OnDeviceArrived;
        _deviceMonitor.DeviceRemoved += OnDeviceRemoved;
        
        // Monitor HID interface GUID and XUsbDevice interface GUID for controllers
        _deviceMonitor.StartMonitoring(DeviceInterfaceIds.HidDevice, DeviceInterfaceIds.XUsbDevice);
        WriteDebug("Started device monitoring for HID and XUsb devices");

        // Handle double-click to refresh
        _notifyIcon.DoubleClick += (sender, e) => RefreshDevices();

        // Handle application exit
        Application.ApplicationExit += (sender, e) =>
        {
            _deviceMonitor?.Dispose();
            _notifyIcon?.Dispose();
        };

            // Run application (no form needed for tray app)
            WriteDebug("Starting application message loop...");
            Application.Run();
            WriteDebug("Application message loop ended.");
        }
        catch (Exception ex)
        {
            WriteDebug($"FATAL EXCEPTION in Main: {ex.Message}");
            WriteDebug($"Stack trace: {ex.StackTrace}");
            
            MessageBox.Show(
                $"A fatal error occurred:\n\n{ex.Message}\n\nCheck the debug log for details.",
                "Controller Switcher - Fatal Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
    {
        WriteDebug($"Unhandled thread exception: {e.Exception.Message}");
        WriteDebug($"Stack trace: {e.Exception.StackTrace}");
        
        try
        {
            MessageBox.Show(
                $"An error occurred:\n\n{e.Exception.Message}\n\nCheck the debug log for details.",
                "Controller Switcher - Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch
        {
            // If MessageBox fails, at least log it
            WriteDebug("Failed to show error dialog");
        }
    }

    private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = e.ExceptionObject as Exception;
        WriteDebug($"Unhandled domain exception: {ex?.Message ?? "Unknown"}");
        WriteDebug($"Stack trace: {ex?.StackTrace ?? "N/A"}");
        WriteDebug($"Is terminating: {e.IsTerminating}");
        
        if (ex != null)
        {
            try
            {
                MessageBox.Show(
                    $"A critical error occurred:\n\n{ex.Message}\n\nThe application may need to close.",
                    "Controller Switcher - Critical Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
                // Ignore if we can't show the dialog
            }
        }
    }

    /// <summary>
    /// Refreshes the device list and updates the menu
    /// </summary>
    private static void RefreshDevices()
    {
        try
        {
            WriteDebug($"[{DateTime.Now:HH:mm:ss}] Refreshing devices...");
            
            // Enumerate devices
            WriteDebug("Calling EnumerateControllerDevices...");
            var rawDevices = _deviceEnumerator!.EnumerateControllerDevices();
            WriteDebug($"EnumerateControllerDevices returned {rawDevices?.Count ?? 0} devices");
            if (rawDevices == null)
            {
                WriteDebug("ERROR: rawDevices is null!");
                return;
            }
            WriteDebug($"Found {rawDevices.Count} raw device(s)");
            foreach (var rawDevice in rawDevices)
            {
                WriteDebug($"  - Raw Device: {rawDevice.Name}");
                WriteDebug($"    InstanceId: {rawDevice.InstanceId}");
                WriteDebug($"    Description: {rawDevice.Description}");
                WriteDebug($"    IsEnabled: {rawDevice.IsEnabled}");
            }
            WriteDebug("");

            // Group devices
            _devices = _groupingService!.GroupDevices(rawDevices);
            WriteDebug($"Grouped into {_devices.Count} controller device(s)");
            foreach (var device in _devices)
            {
                WriteDebug($"  - Controller: {device.DisplayName}");
                WriteDebug($"    InstanceId: {device.InstanceId}");
                WriteDebug($"    VID: {device.VendorId}, PID: {device.ProductId}");
                WriteDebug($"    GroupKey: {device.GroupKey}");
                WriteDebug($"    Composite Devices: {device.CompositeDevices.Count}");
                foreach (var composite in device.CompositeDevices)
                {
                    WriteDebug($"      - Composite: {composite.Name} ({composite.InstanceId})");
                }
                WriteDebug("");
            }

            // Update enabled state
            UpdateDeviceStates();

            // Rebuild menu
            _contextMenu?.Dispose();
            _contextMenu = _menuBuilder!.BuildMenu(
                _devices,
                (sender, e) => Application.Exit(),
                OnDeviceClicked,
                (sender, e) => EnableAllDevices());

            _notifyIcon!.ContextMenuStrip = _contextMenu;

            // Show notification
            _notifyIcon.BalloonTipTitle = "Controller Switcher";
            _notifyIcon.BalloonTipText = $"Found {_devices.Count} controller device(s)";
            _notifyIcon.ShowBalloonTip(2000);
        }
        catch (Exception ex)
        {
            WriteDebug($"EXCEPTION in RefreshDevices: {ex.Message}");
            WriteDebug($"Stack trace: {ex.StackTrace}");
            _notifyIcon!.BalloonTipTitle = "Error";
            _notifyIcon.BalloonTipText = $"Failed to refresh devices: {ex.Message}";
            _notifyIcon.ShowBalloonTip(3000);
        }
    }

    /// <summary>
    /// Updates the enabled state of devices
    /// </summary>
    private static void UpdateDeviceStates()
    {
        // Refresh enabled state for each device
        // This is a simplified check - in a real implementation, you might want to query device state
        foreach (var device in _devices)
        {
            // For now, we'll assume devices are enabled if they're present
            // A more accurate check would query the device state
            device.IsEnabled = true; // Simplified - actual state should be queried
        }
    }

    /// <summary>
    /// Handles device menu item click
    /// </summary>
    private static void OnDeviceClicked(ControllerDevice device)
    {
        try
        {
            WriteDebug($"[OnDeviceClicked] Controller selected: {device.DisplayName}");
            
            var allErrors = new List<string>();
            
            // Always disable all other devices first
            WriteDebug($"[OnDeviceClicked] Disabling all other controllers...");
            var disableResult = _deviceManager!.DisableAllExcept(device, _devices);
            if (!disableResult.Success)
            {
                allErrors.AddRange(disableResult.Errors);
            }

            // Always enable the selected device (even if it was already enabled)
            WriteDebug($"[OnDeviceClicked] Enabling selected controller: {device.DisplayName}");
            var enableResult = _deviceManager.EnableDeviceWithErrors(device);
            if (!enableResult.Success)
            {
                allErrors.AddRange(enableResult.Errors);
            }

            // If there were errors, show messagebox
            if (allErrors.Count > 0)
            {
                var errorMessage = $"Failed to switch to \"{device.DisplayName}\" (Missing admin privileges?):\n\n{string.Join("\n", allErrors)}";
                WriteDebug($"[OnDeviceClicked] Errors occurred: {errorMessage}");
                
                MessageBox.Show(
                    errorMessage,
                    "Controller Switcher - Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                
                // Don't update state if operations failed
                return;
            }

            device.IsEnabled = true;

            // Update other devices' enabled state
            foreach (var otherDevice in _devices)
            {
                if (otherDevice.InstanceId != device.InstanceId)
                {
                    otherDevice.IsEnabled = false;
                }
            }

            // Save persisted state if enabled
            if (_persistEnabled)
            {
                _persistenceService!.SaveEnabledController(device.InstanceId);
                WriteDebug($"[OnDeviceClicked] Saved enabled controller state: {device.InstanceId}");
            }

            // Update menu to reflect new states
            _menuBuilder!.UpdateMenu(_contextMenu!, _devices);
            
            WriteDebug($"[OnDeviceClicked] Successfully switched to: {device.DisplayName}");

            // Show notification
            _notifyIcon!.BalloonTipTitle = "Controller Switcher";
            _notifyIcon.BalloonTipText = $"{device.DisplayName} enabled";
            _notifyIcon.ShowBalloonTip(2000);
        }
        catch (Exception ex)
        {
            WriteDebug($"[OnDeviceClicked] Exception: {ex.Message}");
            WriteDebug($"Stack trace: {ex.StackTrace}");
            
            MessageBox.Show(
                $"An unexpected error occurred while switching to {device.DisplayName}:\n\n{ex.Message}",
                "Controller Switcher - Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// Enables all controller devices
    /// </summary>
    private static void EnableAllDevices()
    {
        try
        {
            WriteDebug($"[EnableAllDevices] Enabling all controllers...");
            
            var allErrors = new List<string>();
            
            // Enable all devices
            foreach (var device in _devices)
            {
                WriteDebug($"[EnableAllDevices] Enabling: {device.DisplayName}");
                var enableResult = _deviceManager!.EnableDeviceWithErrors(device);
                if (!enableResult.Success)
                {
                    allErrors.AddRange(enableResult.Errors);
                }
                else
                {
                    device.IsEnabled = true;
                }
            }

            // If there were errors, show messagebox
            if (allErrors.Count > 0)
            {
                var errorMessage = $"Failed to enable some devices (Missing admin privileges?):\n\n{string.Join("\n", allErrors)}";
                WriteDebug($"[EnableAllDevices] Errors occurred: {errorMessage}");
                
                MessageBox.Show(
                    errorMessage,
                    "Controller Switcher - Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            // Update menu to reflect new states
            _menuBuilder!.UpdateMenu(_contextMenu!, _devices);
            
            WriteDebug($"[EnableAllDevices] Successfully enabled all controllers");

            // Show notification
            _notifyIcon!.BalloonTipTitle = "Controller Switcher";
            _notifyIcon.BalloonTipText = "All controllers enabled";
            _notifyIcon.ShowBalloonTip(2000);
        }
        catch (Exception ex)
        {
            WriteDebug($"[EnableAllDevices] Exception: {ex.Message}");
            WriteDebug($"Stack trace: {ex.StackTrace}");
            
            MessageBox.Show(
                $"An unexpected error occurred while enabling all devices:\n\n{ex.Message}",
                "Controller Switcher - Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// Restores the persisted controller state
    /// </summary>
    private static void RestorePersistedState()
    {
        try
        {
            var savedInstanceId = _persistenceService!.LoadEnabledController();
            if (string.IsNullOrEmpty(savedInstanceId))
                return;

            var device = _devices.FirstOrDefault(d => d.InstanceId.Equals(savedInstanceId, StringComparison.OrdinalIgnoreCase));
            if (device != null && !device.IsEnabled)
            {
                // Enable the saved device and disable others
                _deviceManager!.DisableAllExcept(device, _devices);
                _deviceManager.EnableDevice(device);
                device.IsEnabled = true;

                // Update other devices' enabled state
                foreach (var otherDevice in _devices)
                {
                    if (otherDevice.InstanceId != device.InstanceId)
                    {
                        otherDevice.IsEnabled = false;
                    }
                }

                // Update menu
                _menuBuilder!.UpdateMenu(_contextMenu!, _devices);
            }
        }
        catch
        {
            // Silently fail if restore fails
        }
    }

    /// <summary>
    /// Handles device arrival events
    /// </summary>
    private static void OnDeviceArrived(DeviceEventArgs args)
    {
        WriteDebug($"[OnDeviceArrived] Device arrived: {args.SymLink}");
        
        // Post to UI thread using SynchronizationContext
        if (_uiContext != null)
        {
            _uiContext.Post(_ =>
            {
                // Small delay to allow device to fully initialize
                System.Threading.Thread.Sleep(500);
                
                // Refresh device list
                RefreshDevices();
                
                // Show notification if enabled
                if (_notifyAdded && _notifyIcon != null)
                {
                    _notifyIcon.BalloonTipTitle = "Controller Switcher";
                    _notifyIcon.BalloonTipText = "New controller device detected";
                    _notifyIcon.ShowBalloonTip(2000);
                }
            }, null);
        }
    }

    /// <summary>
    /// Handles device removal events
    /// </summary>
    private static void OnDeviceRemoved(DeviceEventArgs args)
    {
        WriteDebug($"[OnDeviceRemoved] Device removed: {args.SymLink}");
        
        // Post to UI thread using SynchronizationContext
        if (_uiContext != null)
        {
            _uiContext.Post(_ =>
            {
                // Small delay to allow device to fully unregister
                System.Threading.Thread.Sleep(500);
                
                // Refresh device list
                RefreshDevices();
                
                // Show notification if enabled
                if (_notifyRemoved && _notifyIcon != null)
                {
                    _notifyIcon.BalloonTipTitle = "Controller Switcher";
                    _notifyIcon.BalloonTipText = "Controller device removed";
                    _notifyIcon.ShowBalloonTip(2000);
                }
            }, null);
        }
    }
}
