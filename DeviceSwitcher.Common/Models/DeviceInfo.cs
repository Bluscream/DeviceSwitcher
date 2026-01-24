namespace DeviceSwitcher.Common.Models;

/// <summary>
/// Represents a device information entry (used for composite devices)
/// </summary>
public class DeviceInfo
{
    public string InstanceId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
}
