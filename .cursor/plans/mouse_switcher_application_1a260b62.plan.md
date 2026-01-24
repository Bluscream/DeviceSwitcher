---
name: Mouse Switcher Application
overview: Create a .NET 8 Windows Forms tray application that enumerates all connected mice, displays them in a context menu with checkmarks, and allows enabling/disabling individual mice while handling composite devices properly.
todos:
  - id: setup_project
    content: Create .NET 8 Windows Forms project with necessary NuGet packages (System.CommandLine)
    status: completed
  - id: p_invoke_declarations
    content: Create P/Invoke declarations for SetupAPI functions (SetupDiGetClassDevs, SetupDiEnumDeviceInterfaces, SetupDiGetDeviceInterfaceDetail, SetupDiSetClassInstallParams, SetupDiCallClassInstaller, HidD_GetHidGuid)
    status: completed
  - id: device_model
    content: Create MouseDevice model class with properties (InstanceId, Name, Description, IsEnabled, CompositeDevices)
    status: completed
  - id: device_enumerator
    content: Implement DeviceEnumerator service to enumerate all HID mouse devices using SetupAPI
    status: completed
  - id: device_grouping
    content: Implement DeviceGroupingService to group devices by VID/PID and identify main vs composite devices
    status: completed
  - id: device_manager
    content: Implement DeviceManager service to enable/disable devices using SetupAPI
    status: completed
  - id: tray_ui
    content: Create system tray application with NotifyIcon and ContextMenuStrip showing all mice with checkmarks
    status: completed
  - id: menu_builder
    content: Implement TrayMenuBuilder to dynamically build context menu from device list with click handlers
    status: completed
  - id: cli_parser
    content: Implement command-line argument parsing for --persist flag using System.CommandLine
    status: completed
  - id: persistence
    content: Add optional persistence to save/restore last enabled mouse state (if --persist flag is set)
    status: completed
  - id: filtering
    content: Implement filtering logic to exclude virtual/generic devices like HID-compliant mouse without specific VID/PID
    status: completed
isProject: false
---

# Mouse Switcher Application Plan

## Architecture Overview

The application will be a Windows Forms system tray application that:

1. Enumerates all USB/HID mouse devices using Windows SetupAPI
2. Groups composite devices (keyboard functions, media keys, etc.) with their main mouse device
3. Displays devices in a tray icon context menu with checkmarks for enabled devices
4. Enables/disables devices using SetupAPI when selected
5. Optionally persists the last enabled mouse state via command-line argument

## Project Structure

```
MouseSwitcher/
├── MouseSwitcher.csproj          # .NET 8 Windows Forms project
├── Program.cs                     # Entry point, tray icon setup
├── Services/
│   ├── DeviceEnumerator.cs       # SetupAPI P/Invoke and device enumeration
│   ├── DeviceManager.cs          # Enable/disable device functionality
│   └── DeviceGroupingService.cs  # Groups composite devices by VID/PID
├── Models/
│   └── MouseDevice.cs            # Device model with InstanceId, Name, etc.
├── UI/
│   └── TrayMenuBuilder.cs        # Builds context menu from device list
└── Utils/
    └── CommandLineParser.cs      # Parse command-line arguments (using System.CommandLine)
```

## Key Components

### 1. Device Enumeration (`DeviceEnumerator.cs`)

Uses P/Invoke to call Windows SetupAPI functions:

- `HidD_GetHidGuid()` - Get HID class GUID
- `SetupDiGetClassDevs()` - Get device information set
- `SetupDiEnumDeviceInterfaces()` - Enumerate devices
- `SetupDiGetDeviceInterfaceDetail()` - Get device details
- `SetupDiGetDeviceRegistryProperty()` - Get friendly name, instance ID, etc.

Filter devices by:

- Device class (HID)
- Device type (mouse)
- Presence (only currently connected)
- Exclude generic "HID-compliant mouse" entries (filter by specific VID/PID patterns)

### 2. Device Grouping (`DeviceGroupingService.cs`)

Groups devices by extracting VID/PID from InstanceId:

- Parse InstanceId format: `USB\VID_XXXX&PID_YYYY` or `HID\VID_XXXX&PID_YYYY`
- Group devices with matching VID/PID
- Identify main device (USB\VID_XXXX&PID_YYYY\...) vs composite devices (HID\VID_XXXX&PID_YYYY&MI_XX...)
- Main device is the one to enable/disable; composite devices are disabled/enabled together

### 3. Device Management (`DeviceManager.cs`)

Enable/disable functionality using SetupAPI:

- `SetupDiSetClassInstallParams()` with `DICS_DISABLE`/`DICS_ENABLE` flags
- `SetupDiCallClassInstaller()` to execute the change
- Handle all devices in a group (main + composites) together
- Requires administrator privileges

### 4. System Tray UI (`Program.cs`, `TrayMenuBuilder.cs`)

- `NotifyIcon` component for system tray
- `ContextMenuStrip` with dynamic menu items
- Each mouse device as a menu item with:
  - Checkmark (✓) for enabled devices
  - Click handler to toggle enable/disable
- Refresh menu periodically or on device change events
- Exit menu item

### 5. Command Line Parsing (`CommandLineParser.cs`)

Using `System.CommandLine` NuGet package:

- `--persist` or `-p` flag to enable persistence
- Save last enabled mouse InstanceId to config file (JSON)
- Restore on startup if flag is set

## Implementation Details

### P/Invoke Declarations

Key Windows API functions needed:

- `SetupDiGetClassDevs`, `SetupDiEnumDeviceInterfaces`, `SetupDiGetDeviceInterfaceDetail`
- `SetupDiGetDeviceRegistryProperty` (for SPDRP_FRIENDLYNAME, SPDRP_HARDWAREID)
- `SetupDiSetClassInstallParams`, `SetupDiCallClassInstaller`
- `HidD_GetHidGuid`
- `CM_Get_Device_ID_List`, `CM_Locate_DevNode` (alternative for enable/disable)

### Device Filtering Logic

To identify actual mice vs virtual devices:

- Check device class GUID matches HID
- Verify InstanceId contains valid VID/PID (not generic)
- Filter out devices with generic names like "HID-compliant mouse" that don't have specific VID/PID
- Use device capabilities/usage pages to confirm mouse functionality

### Error Handling

- Handle cases where device enumeration fails
- Handle cases where enable/disable fails (device may require reboot)
- Show user-friendly error messages via balloon tips
- Log errors for debugging

## Dependencies

- .NET 8 SDK
- Windows Forms (included in .NET 8)
- System.CommandLine NuGet package (for CLI parsing)
- P/Invoke declarations (no external library needed, but could use PInvoke.Windows if preferred)

## Testing Considerations

- Test with the 4 actual mice provided
- Verify composite devices are grouped correctly
- Verify virtual devices are filtered out
- Test enable/disable functionality
- Test tray menu updates correctly
- Test persistence (if enabled)

## Future Enhancements (Not in Initial Plan)

- Auto-start on Windows boot option
- Hotkey support for quick switching
- Device change notifications (refresh on plug/unplug)
- Settings UI for configuration