using System;
using System.IO;
using System.Text.Json;

namespace PicTool.Core;

public class AppSettings
{
    public string OutputDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "PicTool_Export");
}

public static class SettingsManager
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PicTool",
        "settings.json");

    private static AppSettings? _cachedSettings;

    public static AppSettings Load()
    {
        if (_cachedSettings != null)
            return _cachedSettings;

        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                _cachedSettings = JsonSerializer.Deserialize<AppSettings>(json);
                if (_cachedSettings != null)
                    return _cachedSettings;
            }
        }
        catch
        {
            // 加载失败时使用默认设置
        }

        _cachedSettings = new AppSettings();
        return _cachedSettings;
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(SettingsPath, json);
            _cachedSettings = settings;
        }
        catch
        {
            // 保存失败时忽略
        }
    }
}
