namespace Fleetglass.Platform.Windows;

/// <summary>Maps Fleetglass key names (AutoHotkey spelling, see Core.KeyNames) to Windows virtual-key codes and back.</summary>
public static class VirtualKeys
{
    static readonly Dictionary<string, uint> ToVk = Build();
    static readonly Dictionary<uint, string> FromVk = ToVk
        .Where(kv => kv.Key is not "NumpadEnter")
        .GroupBy(kv => kv.Value).ToDictionary(g => g.Key, g => g.First().Key);

    static Dictionary<string, uint> Build()
    {
        var m = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        for (var c = 'A'; c <= 'Z'; c++) m[c.ToString()] = c;
        for (var c = '0'; c <= '9'; c++) m[c.ToString()] = c;
        for (var i = 1; i <= 24; i++) m[$"F{i}"] = (uint)(0x70 + i - 1);
        for (var i = 0; i <= 9; i++) m[$"Numpad{i}"] = (uint)(0x60 + i);
        (string, uint)[] rest =
        [
            ("NumpadMult", 0x6A), ("NumpadAdd", 0x6B), ("NumpadSub", 0x6D), ("NumpadDot", 0x6E), ("NumpadDiv", 0x6F), ("NumpadEnter", 0x0D),
            ("Space", 0x20), ("Tab", 0x09), ("Enter", 0x0D), ("Escape", 0x1B), ("Backspace", 0x08), ("Delete", 0x2E), ("Insert", 0x2D),
            ("Home", 0x24), ("End", 0x23), ("PgUp", 0x21), ("PgDn", 0x22), ("Up", 0x26), ("Down", 0x28), ("Left", 0x25), ("Right", 0x27),
            ("CapsLock", 0x14), ("ScrollLock", 0x91), ("NumLock", 0x90), ("PrintScreen", 0x2C), ("Pause", 0x13), ("AppsKey", 0x5D),
            ("`", 0xC0), ("-", 0xBD), ("=", 0xBB), ("[", 0xDB), ("]", 0xDD), ("\\", 0xDC), (";", 0xBA), ("'", 0xDE), (",", 0xBC), (".", 0xBE), ("/", 0xBF),
            ("LButton", 0x01), ("RButton", 0x02), ("MButton", 0x04), ("XButton1", 0x05), ("XButton2", 0x06),
        ];
        foreach (var (n, vk) in rest) m[n] = vk;
        return m;
    }

    /// <summary>Key name for a keyboard event; <paramref name="extended"/> distinguishes NumpadEnter from Enter.</summary>
    public static string? NameOf(uint vk, bool extended) =>
        vk == 0x0D && extended ? "NumpadEnter" : FromVk.GetValueOrDefault(vk);

    public static bool Exists(string name) => ToVk.ContainsKey(name) || name.StartsWith("Wheel", StringComparison.Ordinal);
}
