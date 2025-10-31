namespace CleanSpace.Core.Services;

using System.Text.Json;

/// <summary>
/// Manages application configuration and user preferences
/// </summary>
public class ConfigurationService
{
    private readonly string _configPath;
    private AppConfiguration _config;

    public ConfigurationService()
    {
        var configDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CleanSpace"
        );

        Directory.CreateDirectory(configDir);
        _configPath = Path.Combine(configDir, "config.json");

        _config = LoadConfiguration();
    }

    private AppConfiguration LoadConfiguration()
    {
        if (File.Exists(_configPath))
        {
            try
            {
                var json = File.ReadAllText(_configPath);
                return JsonSerializer.Deserialize<AppConfiguration>(json) ?? new AppConfiguration();
            }
            catch
            {
                return new AppConfiguration();
            }
        }

        return new AppConfiguration();
    }

    private void SaveConfiguration()
    {
        var json = JsonSerializer.Serialize(_config, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        File.WriteAllText(_configPath, json);
    }

    public string? GetGeminiApiKey() => _config.GeminiApiKey;

    public void SetGeminiApiKey(string apiKey)
    {
        _config.GeminiApiKey = apiKey;
        SaveConfiguration();
    }
}

public class AppConfiguration
{
    public string? GeminiApiKey { get; set; }
    public bool EnableLogging { get; set; } = true;
    public bool AutoBackup { get; set; } = true;
}
