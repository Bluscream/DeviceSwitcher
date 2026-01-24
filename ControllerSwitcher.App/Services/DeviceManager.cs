using ControllerSwitcher.App.Models;
using DeviceSwitcher.Common.Services;

namespace ControllerSwitcher.App.Services;

/// <summary>
/// Service for enabling and disabling controller devices using Nefarius.Utilities.DeviceManagement
/// </summary>
public class DeviceManager : BaseDeviceManager<Models.ControllerDevice>
{
}
