using System.IO;
using System.Text.Json;

namespace MichelMichels.AI.Taskbar.Settings;

/// <summary>
/// Reads and writes the settings as JSON in %AppData%\MichelMichels.AI.Taskbar\settings.json.
/// </summary>
public sealed class TaskbarSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

    private readonly string settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MichelMichels.AI.Taskbar",
        "settings.json");

    public TaskbarSettings Load()
    {
        try
        {
            if (!File.Exists(settingsPath))
                return new TaskbarSettings();

            using FileStream stream = File.OpenRead(settingsPath);
            return JsonSerializer.Deserialize<TaskbarSettings>(stream, SerializerOptions) ?? new TaskbarSettings();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new TaskbarSettings();
        }
    }

    public void Save(TaskbarSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        using FileStream stream = File.Create(settingsPath);
        JsonSerializer.Serialize(stream, settings, SerializerOptions);
    }
}
