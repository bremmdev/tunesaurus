using System.Text.Json;

namespace Tunesaurus;

/// <summary>Persisted in %LocalAppData%\Tunesaurus\settings.json.</summary>
public sealed record AppSettings(string Tuning = "E Standard", string? MicId = null, string Theme = "System")
{
    public static readonly string[] Themes = ["System", "Light", "Dark"];

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tunesaurus", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch
        {
            return new();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch
        {
            // Not being able to save settings is not worth bothering the user about.
        }
    }
}
