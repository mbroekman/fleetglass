namespace Fleetglass.App;

/// <summary>Append-only error log next to the settings (fleetglass.log), trimmed at 1 MB.</summary>
static class Log
{
    static readonly object Gate = new();
    public static string FilePath => Path.Combine(Fleetglass.Core.SettingsStore.Default().Directory, "fleetglass.log");

    public static void Error(string what, Exception? ex = null) => Write("ERROR", $"{what}{(ex is null ? "" : $": {ex}")}");
    public static void Info(string what) => Write("INFO", what);

    static void Write(string level, string text)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 1_000_000) File.Delete(FilePath);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {text}{Environment.NewLine}");
            }
        }
        catch { /* logging must never take the app down */ }
    }
}
