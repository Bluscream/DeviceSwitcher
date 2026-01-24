using System;
using System.IO;
using System.Text.Json;

namespace ControllerSwitcher.App.Services;

/// <summary>
/// Service for persisting application state
/// </summary>
public class PersistenceService
{
    private readonly string _configFilePath;

    public PersistenceService()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var configDir = Path.Combine(appDataPath, "ControllerSwitcher");
        Directory.CreateDirectory(configDir);
        _configFilePath = Path.Combine(configDir, "config.json");
    }

    /// <summary>
    /// Saves the instance ID of the enabled controller
    /// </summary>
    public void SaveEnabledController(string instanceId)
    {
        try
        {
            var config = new ConfigModel
            {
                EnabledControllerInstanceId = instanceId,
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
    /// Loads the instance ID of the last enabled controller
    /// </summary>
    public string? LoadEnabledController()
    {
        try
        {
            if (!File.Exists(_configFilePath))
                return null;

            var json = File.ReadAllText(_configFilePath);
            var config = JsonSerializer.Deserialize<ConfigModel>(json);

            return config?.EnabledControllerInstanceId;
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
    public string? EnabledControllerInstanceId { get; set; }
    public DateTime LastUpdated { get; set; }
}
