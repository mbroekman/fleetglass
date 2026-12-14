namespace Fleetglass.Core;

[Flags]
public enum KeyModifiers { None = 0, Ctrl = 1, Alt = 2, Shift = 4, Win = 8 }

/// <summary>
/// OS-neutral hotkey. <see cref="Key"/> and <see cref="Prefix"/> use AutoHotkey-style key names
/// ("1", "A", "F5", "Numpad1", "XButton1"), which the platform layer maps to its own key codes.
/// <see cref="Prefix"/> is a non-modifier key that must be held, as in AutoHotkey's "XButton1 &amp; 1".
/// </summary>
public sealed record Hotkey(KeyModifiers Modifiers, string Key, string? Prefix = null)
{
    /// <summary>AutoHotkey notation, the format the settings window edits ("^!1", "XButton1 &amp; 1").</summary>
    public string ToAhkString()
    {
        var sym = (Modifiers.HasFlag(KeyModifiers.Ctrl) ? "^" : "") + (Modifiers.HasFlag(KeyModifiers.Alt) ? "!" : "")
            + (Modifiers.HasFlag(KeyModifiers.Shift) ? "+" : "") + (Modifiers.HasFlag(KeyModifiers.Win) ? "#" : "");
        return Prefix is null ? sym + Key : $"{sym}{Prefix} & {Key}";
    }

    public override string ToString()
    {
        var parts = new List<string>();
        foreach (var m in new[] { KeyModifiers.Ctrl, KeyModifiers.Alt, KeyModifiers.Shift, KeyModifiers.Win })
            if (Modifiers.HasFlag(m)) parts.Add(m.ToString());
        if (Prefix is not null) parts.Add(Prefix);
        parts.Add(Key);
        return string.Join("+", parts);
    }
}
