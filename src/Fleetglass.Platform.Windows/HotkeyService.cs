namespace Fleetglass.Platform.Windows;

/// <summary>
/// Global keyboard hotkeys via RegisterHotKey on a dedicated message-loop thread.
/// Callbacks run on that thread; marshal to the UI thread yourself.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    [Flags] public enum Mods : uint { None = 0, Alt = Native.MOD_ALT, Ctrl = Native.MOD_CONTROL, Shift = Native.MOD_SHIFT, Win = Native.MOD_WIN }

    readonly Thread _thread;
    readonly Dictionary<int, Action> _handlers = new();
    uint _threadId;
    readonly ManualResetEventSlim _ready = new();

    public HotkeyService(IEnumerable<(Mods mods, uint vk, Action handler)> hotkeys)
    {
        var list = hotkeys.ToList();
        _thread = new Thread(() => Loop(list)) { IsBackground = true, Name = "Fleetglass hotkeys" };
        _thread.Start();
        _ready.Wait();
    }

    /// <summary>Hotkeys that could not be registered (already taken by another app).</summary>
    public List<(Mods mods, uint vk)> Failed { get; } = new();

    void Loop(List<(Mods mods, uint vk, Action handler)> hotkeys)
    {
        _threadId = Native.GetCurrentThreadId();
        var id = 1;
        foreach (var (mods, vk, handler) in hotkeys)
        {
            if (Native.RegisterHotKey(0, id, (uint)mods | Native.MOD_NOREPEAT, vk)) _handlers[id] = handler;
            else Failed.Add((mods, vk));
            id++;
        }
        _ready.Set();
        while (Native.GetMessage(out var msg, 0, 0, 0) > 0)
            if (msg.message == Native.WM_HOTKEY && _handlers.TryGetValue((int)msg.wParam, out var h)) h();
        foreach (var hid in _handlers.Keys) Native.UnregisterHotKey(0, hid);
    }

    public void Dispose()
    {
        Native.PostThreadMessage(_threadId, Native.WM_QUIT, 0, 0);
        _thread.Join(1000);
    }
}
