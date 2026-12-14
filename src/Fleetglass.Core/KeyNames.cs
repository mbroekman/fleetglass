namespace Fleetglass.Core;

/// <summary>The key names Fleetglass understands, in AutoHotkey spelling, with case-insensitive lookup.</summary>
public static class KeyNames
{
    static readonly Dictionary<string, string> Canonical = Build();

    static Dictionary<string, string> Build()
    {
        var names = new List<string>();
        for (var c = 'A'; c <= 'Z'; c++) names.Add(c.ToString());
        for (var c = '0'; c <= '9'; c++) names.Add(c.ToString());
        for (var i = 1; i <= 24; i++) names.Add($"F{i}");
        for (var i = 0; i <= 9; i++) names.Add($"Numpad{i}");
        names.AddRange([
            "NumpadDot", "NumpadDiv", "NumpadMult", "NumpadAdd", "NumpadSub", "NumpadEnter",
            "Space", "Tab", "Enter", "Escape", "Backspace", "Delete", "Insert", "Home", "End", "PgUp", "PgDn",
            "Up", "Down", "Left", "Right", "CapsLock", "ScrollLock", "NumLock", "PrintScreen", "Pause", "AppsKey",
            "LButton", "RButton", "MButton", "XButton1", "XButton2", "WheelUp", "WheelDown", "WheelLeft", "WheelRight",
            "`", "-", "=", "[", "]", "\\", ";", "'", ",", ".", "/",
        ]);
        var map = names.ToDictionary(n => n, n => n, StringComparer.OrdinalIgnoreCase);
        // AutoHotkey aliases
        map["Esc"] = "Escape"; map["BS"] = "Backspace"; map["Del"] = "Delete"; map["Ins"] = "Insert";
        map["Return"] = "Enter"; map["PageUp"] = "PgUp"; map["PageDown"] = "PgDn";
        return map;
    }

    /// <summary>Canonical spelling of a key name, or null if unknown.</summary>
    public static string? Normalize(string name) => Canonical.TryGetValue(name.Trim(), out var n) ? n : null;

    public static bool IsMouse(string key) => key is "LButton" or "RButton" or "MButton" or "XButton1" or "XButton2"
        or "WheelUp" or "WheelDown" or "WheelLeft" or "WheelRight";
}
