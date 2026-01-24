using DeviceSwitcher.Common.Services;
using MouseSwitcher.App.Models;

namespace MouseSwitcher.App.Services;

/// <summary>
/// Service for enabling and disabling mouse devices using Nefarius.Utilities.DeviceManagement
/// </summary>
public class DeviceManager : BaseDeviceManager<Models.MouseDevice>
{
}
