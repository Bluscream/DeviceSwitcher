using System;
using System.IO;
using System.Text.Json;

namespace MouseSwitcher.App.Services;

/// <summary>
/// Service for persisting application state
/// </summary>
public class PersistenceService
{
    private readonly string _configFilePath;

    public PersistenceService()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var configDir = Path.Combine(appDataPath, "MouseSwitcher");
        Directory.CreateDirectory(configDir);
        _configFilePath = Path.Combine(configDir, "config.json");
    }

    /// <summary>
    /// Saves the instance ID of the enabled mouse
    /// </summary>
    public void SaveEnabledMouse(string instanceId)
    {
        try
        {
            var config = new ConfigModel
            {
                EnabledMouseInstanceId = instanceId,
                LastUpdated = DateTime.UtcNow
            };

            var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_configFilePath, json);
        }
        catch
        {
            // Silently fail if we can't save
        }
    }

    /// <summary>
    /// Loads the instance ID of the last enabled mouse
    /// </summary>
    public string? LoadEnabledMouse()
    {
        try
        {
            if (!File.Exists(_configFilePath))
                return null;

            var json = File.ReadAllText(_configFilePath);
            var config = JsonSerializer.Deserialize<ConfigModel>(json);

            return config?.EnabledMouseInstanceId;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Configuration model for persistence
/// </summary>
internal class ConfigModel
{
    public string? EnabledMouseInstanceId { get; set; }
    public DateTime LastUpdated { get; set; }
}
