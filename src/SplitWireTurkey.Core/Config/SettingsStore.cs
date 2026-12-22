using System.Text.Json;
using SplitWireTurkey.Core.Models;

namespace SplitWireTurkey.Core.Config;

/// <summary>
/// Linux XDG (~/.config/splitwire-turkey/settings.json) ayar kalıcılığı.
/// </summary>
public static class SettingsStore
{
    public static string GetSettingsPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "splitwire-turkey",
            "settings.json");

    public static LinuxAppSettings Load()
    {
        try
        {
            var path = GetSettingsPath();
            if (!File.Exists(path))
                return new LinuxAppSettings();

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<LinuxAppSettings>(json) ?? new LinuxAppSettings();
        }
        catch
        {
            return new LinuxAppSettings();
        }
    }

    public static void Save(LinuxAppSettings settings)
    {
        try
        {
            var path = GetSettingsPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch
        {
            // Ayar kaydı hatası uygulamayı durdurmamalı
        }
    }
}
