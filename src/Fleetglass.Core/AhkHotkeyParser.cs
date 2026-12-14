namespace Fleetglass.Core;

/// <summary>Translates EVE-X-Preview (AutoHotkey v2) hotkey strings into <see cref="Hotkey"/>.</summary>
public static class AhkHotkeyParser
{
    static readonly Dictionary<string, KeyModifiers> ModifierNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ctrl"] = KeyModifiers.Ctrl, ["Control"] = KeyModifiers.Ctrl, ["LCtrl"] = KeyModifiers.Ctrl, ["RCtrl"] = KeyModifiers.Ctrl,
        ["LControl"] = KeyModifiers.Ctrl, ["RControl"] = KeyModifiers.Ctrl,
        ["Alt"] = KeyModifiers.Alt, ["LAlt"] = KeyModifiers.Alt, ["RAlt"] = KeyModifiers.Alt,
        ["Shift"] = KeyModifiers.Shift, ["LShift"] = KeyModifiers.Shift, ["RShift"] = KeyModifiers.Shift,
        ["LWin"] = KeyModifiers.Win, ["RWin"] = KeyModifiers.Win, ["Win"] = KeyModifiers.Win,
    };

    /// <returns>The hotkey, or null with <paramref name="error"/> set when it cannot be translated.</returns>
    public static Hotkey? Parse(string? text, out string? error)
    {
        error = null;
        var s = text?.Trim() ?? "";
        if (s.Length == 0) { error = "empty"; return null; }

        string? prefix = null;
        var amp = s.IndexOf(" & ", StringComparison.Ordinal);
        if (amp >= 0)
        {
            // Custom combination "A & B": A is held while B is pressed.
            // EVE-X-Preview also writes modifier symbols before the first key ("^XButton1 & 1"); they apply to the whole hotkey.
            var left = s[..amp].Trim();
            var leftMods = ParseSymbols(ref left);
            s = s[(amp + 3)..].Trim();
            if (ModifierNames.TryGetValue(left, out var m)) return Finish(leftMods | m | ParseSymbols(ref s), s, null, out error);
            prefix = KeyNames.Normalize(left);
            if (prefix is null) { error = $"unknown key '{left}'"; return null; }
            return Finish(leftMods | ParseSymbols(ref s), s, prefix, out error);
        }

        var mods = ParseSymbols(ref s);
        return Finish(mods, s, prefix, out error);
    }

    // Leading AHK symbols: ^ Ctrl, ! Alt, + Shift, # Win; *, ~, $ change matching behaviour and are dropped.
    static KeyModifiers ParseSymbols(ref string s)
    {
        var mods = KeyModifiers.None;
        var i = 0;
        // Keep the last char: "+" or "^" alone is a key, not a modifier.
        while (i < s.Length - 1)
        {
            var c = s[i];
            if (c == '^') mods |= KeyModifiers.Ctrl;
            else if (c == '!') mods |= KeyModifiers.Alt;
            else if (c == '+') mods |= KeyModifiers.Shift;
            else if (c == '#') mods |= KeyModifiers.Win;
            else if (c is '*' or '~' or '$' or '<' or '>') { }
            else break;
            i++;
        }
        s = s[i..].Trim();
        return mods;
    }

    static Hotkey? Finish(KeyModifiers mods, string key, string? prefix, out string? error)
    {
        error = null;
        if (key.EndsWith(" Up", StringComparison.OrdinalIgnoreCase)) { error = "key-up hotkeys are not supported"; return null; }
        var k = KeyNames.Normalize(key);
        if (k is null) { error = $"unknown key '{key}'"; return null; }
        return new Hotkey(mods, k, prefix);
    }
}
