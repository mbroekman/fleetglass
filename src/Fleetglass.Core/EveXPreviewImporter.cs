using System.Globalization;
using System.Text.Json.Nodes;

namespace Fleetglass.Core;

/// <summary>Reads an EVE-X-Preview.json into Fleetglass settings. The source file is only read.</summary>
public static class EveXPreviewImporter
{
    public sealed record Result(FleetglassSettings Settings, IReadOnlyList<string> Warnings);

    public static Result ImportFile(string path) => Import(File.ReadAllText(path));

    public static Result Import(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException("Not an EVE-X-Preview settings file.");
        var hasGlobal = root["global_Settings"] is JsonObject;
        var hasProfiles = root["_Profiles"] is JsonObject;
        if (!hasGlobal && !hasProfiles)
            throw new InvalidDataException("Not an EVE-X-Preview settings file (missing 'global_Settings' and '_Profiles').");

        var warnings = new List<string>();
        var s = new FleetglassSettings { Profiles = new(StringComparer.OrdinalIgnoreCase) };

        if (root["global_Settings"] is JsonObject g)
        {
            var gs = s.Global;
            gs.SuspendHotkey = HotkeyOrNull(Str(g, "Suspend_Hotkeys_Hotkey"), "Suspend hotkey", warnings);
            gs.GlobalHotkeys = Bool(g, "Global_Hotkeys", gs.GlobalHotkeys);
            gs.LastUsedProfile = Str(g, "LastUsedProfile") ?? gs.LastUsedProfile;
            gs.MinimizeDelayMs = Math.Max(50, Int(g, "Minimize_Delay", gs.MinimizeDelayMs));
            gs.PerformanceLog = Bool(g, "Performance_Log", false);
            if (g["ThumbnailStartLocation"] is JsonObject loc) gs.ThumbnailStartLocation = RectOf(loc);
            gs.ThumbnailBackgroundColor = Color(Str(g, "ThumbnailBackgroundColor")) ?? gs.ThumbnailBackgroundColor;
            gs.ThumbnailSnap = Bool(g, "ThumbnailSnap", gs.ThumbnailSnap);
            gs.ThumbnailSnapDistance = Int(g, "ThumbnailSnap_Distance", gs.ThumbnailSnapDistance);
            if (g["ThumbnailMinimumSize"] is JsonObject min)
                gs.ThumbnailMinimumSize = new Size(Int(min, "width", 50), Int(min, "height", 50));
        }

        if (root["_Profiles"] is JsonObject profiles)
            foreach (var (name, node) in profiles)
                if (node is JsonObject p) s.Profiles[name] = ImportProfile(name, p, warnings);

        if (s.Profiles.Count == 0) s.Profiles["Default"] = new Profile();
        if (!s.Profiles.ContainsKey(s.Global.LastUsedProfile)) s.Global.LastUsedProfile = s.Profiles.Keys.First();
        return new Result(s, warnings);
    }

    static Profile ImportProfile(string profileName, JsonObject p, List<string> warnings)
    {
        var profile = new Profile();
        var where = $"profile '{profileName}'";

        if (p["Client Settings"] is JsonObject c)
        {
            profile.Client.MinimizeInactiveClients = Bool(c, "MinimizeInactiveClients", false);
            profile.Client.AlwaysMaximize = Bool(c, "AlwaysMaximize", false);
            profile.Client.TrackClientPositions = Bool(c, "TrackClientPossitions", false);
            profile.Client.DontMinimizeClients = Names(c["Dont_Minimize_Clients"]).Where(n => !IsExampleName(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        if (p["Thumbnail Settings"] is JsonObject t)
        {
            var ts = profile.Thumbnails;
            ts.ShowTextOverlay = Bool(t, "ShowThumbnailTextOverlay", ts.ShowTextOverlay);
            ts.TextColor = Color(Str(t, "ThumbnailTextColor")) ?? ts.TextColor;
            ts.TextSize = Int(t, "ThumbnailTextSize", ts.TextSize);
            ts.TextFont = Str(t, "ThumbnailTextFont") ?? ts.TextFont;
            if (t["ThumbnailTextMargins"] is JsonObject m) { ts.TextMarginX = Int(m, "x", ts.TextMarginX); ts.TextMarginY = Int(m, "y", ts.TextMarginY); }
            ts.ShowActiveBorder = Bool(t, "ShowClientHighlightBorder", ts.ShowActiveBorder);
            ts.ActiveBorderColor = Color(Str(t, "ClientHighligtColor")) ?? ts.ActiveBorderColor;
            ts.ActiveBorderThickness = Int(t, "ClientHighligtBorderthickness", ts.ActiveBorderThickness);
            ts.ShowInactiveBorders = Bool(t, "ShowAllColoredBorders", ts.ShowInactiveBorders);
            ts.InactiveBorderColor = Color(Str(t, "InactiveClientBorderColor")) ?? ts.InactiveBorderColor;
            ts.InactiveBorderThickness = Int(t, "InactiveClientBorderthickness", ts.InactiveBorderThickness);
            ts.HideOnLostFocus = Bool(t, "HideThumbnailsOnLostFocus", ts.HideOnLostFocus);
            ts.Opacity = Math.Clamp(Int(t, "ThumbnailOpacity", ts.Opacity), 0, 100);
            ts.AlwaysOnTop = Bool(t, "ShowThumbnailsAlwaysOnTop", ts.AlwaysOnTop);
            ts.ArrangePerRow = Math.Max(1, Int(t, "Arrange_PerRow", ts.ArrangePerRow));
            ts.ArrangeWidth = Int(t, "Arrange_Width", 0);
            ts.ArrangeHeight = Int(t, "Arrange_Height", 0);
            ts.ArrangeGap = Math.Max(0, Int(t, "Arrange_Gap", 0));
            ts.CycleInScreenOrder = Bool(t, "Cycle_ScreenOrder", ts.CycleInScreenOrder);
        }

        // Array of single-entry objects: [{"Name": "hotkey"}, ...]
        if (p["Hotkeys"] is JsonArray hotkeys)
            foreach (var entry in hotkeys.OfType<JsonObject>())
                foreach (var (character, value) in entry)
                {
                    if (IsExampleName(character)) continue;
                    if (HotkeyOrNull(AsString(value), $"{where}, hotkey for {character}", warnings) is { } hk)
                        profile.Hotkeys[CleanName(character)] = hk;
                }

        if (p["Hotkey Groups"] is JsonObject groups)
            foreach (var (groupName, node) in groups)
                if (node is JsonObject grp)
                    profile.HotkeyGroups[groupName] = new HotkeyGroup
                    {
                        Characters = Names(grp["Characters"]).Select(CleanName).ToList(),
                        Forwards = HotkeyOrNull(Str(grp, "ForwardsHotkey"), $"{where}, group '{groupName}' forwards", warnings),
                        Backwards = HotkeyOrNull(Str(grp, "BackwardsHotkey"), $"{where}, group '{groupName}' backwards", warnings),
                    };

        if (p["Thumbnail Positions"] is JsonObject tp)
            foreach (var (n, node) in tp)
                if (node is JsonObject r) profile.ThumbnailPositions[CleanName(n)] = RectOf(r);

        if (p["Client Possitions"] is JsonObject cp)
            foreach (var (n, node) in cp)
                if (node is JsonObject r)
                    profile.ClientPositions[CleanName(n)] = new ClientPlacement(
                        Int(r, "x", 0), Int(r, "y", 0), Int(r, "width", 0), Int(r, "height", 0), Bool(r, "IsMaximized", false));

        if (p["Thumbnail Visibility"] is JsonObject vis)
            foreach (var (n, _) in vis) profile.HiddenThumbnails.Add(CleanName(n));

        if (p["Custom Colors"] is JsonObject cc)
        {
            profile.CustomColorsActive = Bool(cc, "cColorActive", false);
            if (cc["cColors"] is JsonObject colors)
            {
                var names = Names(colors["CharNames"]);
                var text = Names(colors["TextColor"]);
                var border = Names(colors["Bordercolor"]);
                var inactive = Names(colors["IABordercolor"]);
                for (var i = 0; i < names.Count; i++)
                {
                    if (IsExampleName(names[i])) continue;
                    profile.CustomColors[CleanName(names[i])] = new CharacterColors(
                        Color(text.ElementAtOrDefault(i)), Color(border.ElementAtOrDefault(i)), Color(inactive.ElementAtOrDefault(i)));
                }
            }
        }
        return profile;
    }

    // EVE-X-Preview ships placeholder rows ("Example Name1", "Example Char") in its defaults.
    static bool IsExampleName(string n) => n.StartsWith("Example ", StringComparison.OrdinalIgnoreCase);

    /// <summary>Same as EVE-X-Preview's CleanTitle: strips a leading "EVE - ".</summary>
    public static string CleanName(string n) =>
        EveClient.CharacterFromTitle(n) ?? (n.StartsWith("EVE", StringComparison.OrdinalIgnoreCase) && n.Length == 3 ? "" : n.Trim());

    static Hotkey? HotkeyOrNull(string? text, string what, List<string> warnings)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var hk = AhkHotkeyParser.Parse(text, out var error);
        if (hk is null) warnings.Add($"{what}: '{text}' skipped ({error}).");
        return hk;
    }

    static Rect RectOf(JsonObject o) => new(Int(o, "x", 0), Int(o, "y", 0), Int(o, "width", 0), Int(o, "height", 0));

    static List<string> Names(JsonNode? n) =>
        n is JsonArray a ? a.Select(AsString).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToList() : [];

    static string? Str(JsonObject o, string key) => AsString(o[key]);

    static string? AsString(JsonNode? n) => n is JsonValue v
        ? v.TryGetValue<string>(out var s) ? s : v.ToJsonString()
        : null;

    // EVE-X-Preview stores numbers and booleans as numbers, strings ("10") or true/false.
    static int Int(JsonObject o, string key, int fallback)
    {
        var s = Str(o, key);
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? (int)Math.Round(d) : fallback;
    }

    static bool Bool(JsonObject o, string key, bool fallback) => Str(o, key)?.Trim().ToLowerInvariant() switch
    {
        "1" or "true" => true,
        "0" or "false" or "" => false,
        _ => fallback,
    };

    /// <summary>"#RRGGBB", "RRGGBB", "0xRRGGBB" → "#RRGGBB"; anything else → null.</summary>
    static string? Color(string? c)
    {
        if (string.IsNullOrWhiteSpace(c)) return null;
        var hex = c.Trim().TrimStart('#');
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = hex[2..];
        return hex.Length == 6 && hex.All(Uri.IsHexDigit) ? "#" + hex.ToUpperInvariant() : null;
    }
}
