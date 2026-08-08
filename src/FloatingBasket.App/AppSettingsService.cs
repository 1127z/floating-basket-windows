using System.IO;
using System.Text.Json;
using FloatingBasket.Core;

namespace FloatingBasket.App;

public sealed record AppSettings(
    double HoopHeightFraction = 0.35,
    PlayMode Mode = PlayMode.FreePlay,
    string? DisplayDeviceName = null,
    double LaunchSensitivity = 1,
    GravityPreset Gravity = GravityPreset.Normal,
    bool ShowScoreboard = true);

public sealed class AppSettingsService
{
    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FloatingBasket");

    private string SettingsPath => Path.Combine(_directory, "settings.json");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return new AppSettings();
            return Parse(File.ReadAllText(SettingsPath));
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
        catch (IOException)
        {
            return new AppSettings();
        }
    }

    public static AppSettings Parse(string json)
    {
            var settings = JsonSerializer.Deserialize<AppSettings>(json);
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return settings is null
                ? new AppSettings()
                : settings with
                {
                    HoopHeightFraction = Math.Clamp(settings.HoopHeightFraction, 0.15, 0.8),
                    LaunchSensitivity = root.TryGetProperty(nameof(AppSettings.LaunchSensitivity), out _)
                        ? Math.Clamp(settings.LaunchSensitivity, 0.5, 1.5)
                        : 1,
                    Gravity = root.TryGetProperty(nameof(AppSettings.Gravity), out _) && Enum.IsDefined(settings.Gravity)
                        ? settings.Gravity
                        : GravityPreset.Normal,
                    ShowScoreboard = root.TryGetProperty(nameof(AppSettings.ShowScoreboard), out _)
                        ? settings.ShowScoreboard
                        : true
                };
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(_directory);
        var temporary = SettingsPath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, SettingsPath, true);
    }
}
