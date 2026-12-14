namespace Fleetglass.Core;

public record struct Rect(int X, int Y, int Width, int Height);
public record struct Size(int Width, int Height);

public sealed class FleetglassSettings
{
    public const int CurrentSchemaVersion = 1;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public GlobalSettings Global { get; set; } = new();
    public Dictionary<string, Profile> Profiles { get; set; } = new(StringComparer.OrdinalIgnoreCase) { ["Default"] = new() };

    /// <summary>JSON deserialization drops the case-insensitive comparers; restore them.</summary>
    public void RestoreComparers()
    {
        var ci = StringComparer.OrdinalIgnoreCase;
        Profiles = new(Profiles, ci);
        foreach (var p in Profiles.Values)
        {
            p.Hotkeys = new(p.Hotkeys, ci);
            p.HotkeyGroups = new(p.HotkeyGroups, ci);
            p.ThumbnailPositions = new(p.ThumbnailPositions, ci);
            p.ClientPositions = new(p.ClientPositions, ci);
            p.HiddenThumbnails = new(p.HiddenThumbnails, ci);
            p.CustomColors = new(p.CustomColors, ci);
        }
    }

    public Profile ActiveProfile =>
        Profiles.TryGetValue(Global.LastUsedProfile, out var p) ? p : Profiles.Values.First();
}

/// <summary>Defaults match EVE-X-Preview's DefaultJSON.</summary>
public sealed class GlobalSettings
{
    public Hotkey? SuspendHotkey { get; set; }
    /// <summary>True: hotkeys work everywhere. False: only while an EVE client has focus.</summary>
    public bool GlobalHotkeys { get; set; } = true;
    public string LastUsedProfile { get; set; } = "Default";
    public int MinimizeDelayMs { get; set; } = 100;
    public bool PerformanceLog { get; set; }
    public Rect ThumbnailStartLocation { get; set; } = new(20, 20, 250, 140);
    public string ThumbnailBackgroundColor { get; set; } = "#57504E";
    public bool ThumbnailSnap { get; set; } = true;
    public int ThumbnailSnapDistance { get; set; } = 20;
    public Size ThumbnailMinimumSize { get; set; } = new(50, 50);
    public UpdateSettings Updates { get; set; } = new();
}

public sealed class UpdateSettings
{
    public bool CheckAutomatically { get; set; } = true;
    public bool IncludePrereleases { get; set; }
    public string? SkippedVersion { get; set; }
}

public sealed class Profile
{
    public ClientSettings Client { get; set; } = new();
    public ThumbnailSettings Thumbnails { get; set; } = new();
    /// <summary>Character name → hotkey that activates that client.</summary>
    public Dictionary<string, Hotkey> Hotkeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, HotkeyGroup> HotkeyGroups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Rect> ThumbnailPositions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, ClientPlacement> ClientPositions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Characters whose thumbnail is hidden.</summary>
    public HashSet<string> HiddenThumbnails { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool CustomColorsActive { get; set; }
    public Dictionary<string, CharacterColors> CustomColors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ClientSettings
{
    public bool MinimizeInactiveClients { get; set; }
    public bool AlwaysMaximize { get; set; }
    public bool TrackClientPositions { get; set; }
    public List<string> DontMinimizeClients { get; set; } = [];
}

public sealed class ThumbnailSettings
{
    public bool ShowTextOverlay { get; set; } = true;
    public string TextColor { get; set; } = "#FAC57A";
    public int TextSize { get; set; } = 12;
    public string TextFont { get; set; } = "Gill Sans MT";
    public int TextMarginX { get; set; } = 15;
    public int TextMarginY { get; set; } = 5;
    public bool ShowActiveBorder { get; set; } = true;
    public string ActiveBorderColor { get; set; } = "#E36A0D";
    public int ActiveBorderThickness { get; set; } = 4;
    public bool ShowInactiveBorders { get; set; }
    public string InactiveBorderColor { get; set; } = "#8A8A8A";
    public int InactiveBorderThickness { get; set; } = 2;
    public bool HideOnLostFocus { get; set; }
    public int Opacity { get; set; } = 80;
    public bool AlwaysOnTop { get; set; } = true;
    public int ArrangePerRow { get; set; } = 4;
    public int ArrangeWidth { get; set; }
    public int ArrangeHeight { get; set; }
    public int ArrangeGap { get; set; }
    public bool CycleInScreenOrder { get; set; } = true;
}

public sealed class HotkeyGroup
{
    public List<string> Characters { get; set; } = [];
    public Hotkey? Forwards { get; set; }
    public Hotkey? Backwards { get; set; }
}

public record struct ClientPlacement(int X, int Y, int Width, int Height, bool IsMaximized);

public sealed record CharacterColors(string? Text, string? ActiveBorder, string? InactiveBorder);
