using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fleetglass.Core;

/// <summary>Loads and saves <see cref="FleetglassSettings"/> as JSON, atomically, with rolling backups.</summary>
public sealed class SettingsStore(string directory)
{
    public const int MaxBackups = 10;

    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string Directory { get; } = directory;
    public string FilePath => Path.Combine(Directory, "settings.json");
    public string BackupDirectory => Path.Combine(Directory, "backups");

    /// <summary>
    /// %APPDATA%\Fleetglass on Windows, ~/Library/Application Support/Fleetglass on macOS. Not %LOCALAPPDATA%: the
    /// installer owns %LOCALAPPDATA%\Fleetglass and removes it on uninstall.
    /// </summary>
    public static SettingsStore Default() =>
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Fleetglass"));

    public bool Exists => File.Exists(FilePath);

    /// <summary>Settings from disk, or defaults when there is no file. Missing properties get their defaults.</summary>
    public FleetglassSettings Load()
    {
        if (!Exists) return new FleetglassSettings();
        var settings = JsonSerializer.Deserialize<FleetglassSettings>(File.ReadAllText(FilePath), Json)
            ?? throw new InvalidDataException($"{FilePath} is empty.");
        if (settings.SchemaVersion > FleetglassSettings.CurrentSchemaVersion)
            throw new InvalidDataException(
                $"{FilePath} was written by a newer Fleetglass (schema {settings.SchemaVersion}). Update Fleetglass first.");
        settings.RestoreComparers();
        if (settings.Profiles.Count == 0) settings.Profiles["Default"] = new Profile();
        if (settings.SchemaVersion < FleetglassSettings.CurrentSchemaVersion)
        {
            Backup($"before-schema-{FleetglassSettings.CurrentSchemaVersion}");
            settings.SchemaVersion = FleetglassSettings.CurrentSchemaVersion; // no structural migrations yet
        }
        return settings;
    }

    /// <summary>Write via a temp file and an atomic replace, so a crash never leaves a half-written file.</summary>
    public void Save(FleetglassSettings settings)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, Json));
        File.Move(tmp, FilePath, overwrite: true);
    }

    /// <summary>Copy the current file into backups/ and keep only the newest <see cref="MaxBackups"/>.</summary>
    public string? Backup(string reason)
    {
        if (!Exists) return null;
        System.IO.Directory.CreateDirectory(BackupDirectory);
        var target = Path.Combine(BackupDirectory, $"settings-{DateTime.Now:yyyyMMdd-HHmmss-fff}-{reason}.json");
        File.Copy(FilePath, target, overwrite: true);
        foreach (var old in new DirectoryInfo(BackupDirectory).GetFiles("settings-*.json")
                     .OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(MaxBackups))
            old.Delete();
        return target;
    }
}
