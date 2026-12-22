using System.Diagnostics;
using System.Text.Json;

namespace SplitWireTurkey.Core.Localization;

/// <summary>
/// Platform-bağımsız çoklu dil yöneticisi (TR, EN, RU, ES).
/// </summary>
public static class LanguageManager
{
    private static Dictionary<string, JsonElement> _translations = new();
    private static string _currentLanguage = "TR";

    public static string CurrentLanguage => _currentLanguage;

    public static readonly IReadOnlyList<string> SupportedLanguages = new[] { "TR", "EN", "RU", "ES" };

    public static bool LoadLanguage(string languageCode, string? baseDirectory = null)
    {
        try
        {
            _currentLanguage = string.IsNullOrWhiteSpace(languageCode) ? "TR" : languageCode.ToUpperInvariant();
            var fileName = $"{_currentLanguage.ToLowerInvariant()}.json";

            var path = ResolveLanguagePath(fileName, baseDirectory)
                ?? (_currentLanguage != "TR" ? ResolveLanguagePath("tr.json", baseDirectory) : null);

            if (path == null)
                return false;

            var jsonContent = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(jsonContent);
            if (parsed == null)
                return false;

            _translations = parsed;
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Dil yüklenirken hata: {ex.Message}");
            return false;
        }
    }

    private static string? ResolveLanguagePath(string fileName, string? baseDirectory)
    {
        var baseDir = baseDirectory ?? AppDomain.CurrentDomain.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "res", "Languages", fileName),
            Path.Combine(baseDir, "Languages", fileName),
            Path.Combine("/usr/lib/splitwire-turkey/res/Languages", fileName)
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    public static string GetText(string key, params object[] args)
    {
        if (_translations.TryGetValue(key, out var element) && element.ValueKind == JsonValueKind.String)
        {
            var text = element.GetString();
            if (!string.IsNullOrEmpty(text))
                return FormatSafe(text, args);
        }
        return key;
    }

    public static string GetText(string category, string key, params object[] args)
    {
        if (_translations.TryGetValue(category, out var categoryElement) &&
            categoryElement.ValueKind == JsonValueKind.Object &&
            categoryElement.TryGetProperty(key, out var value) &&
            value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();
            if (!string.IsNullOrEmpty(text))
                return FormatSafe(text, args);
        }
        return $"{category}.{key}";
    }

    private static string FormatSafe(string text, object[] args)
    {
        if (args is not { Length: > 0 })
            return text;

        try
        {
            return string.Format(text, args);
        }
        catch
        {
            return text;
        }
    }
}
