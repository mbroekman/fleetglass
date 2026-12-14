namespace Fleetglass.Platform.Windows;

/// <summary>
/// Out-of-context WinEvent hooks for window changes that matter to Fleetglass. Must be created on a thread that
/// pumps messages (the UI thread); <paramref name="changed"/> runs on that thread.
/// </summary>
public sealed class WindowEvents : IDisposable
{
    const uint Foreground = 0x0003, MinimizeStart = 0x0016, MinimizeEnd = 0x0017, Destroy = 0x8001, Show = 0x8002, NameChange = 0x800C;
    readonly List<nint> _hooks = [];
    readonly Native.WinEventProc _proc; // kept alive for the native callback

    public WindowEvents(Action<nint> changed)
    {
        _proc = (_, ev, hwnd, idObject, idChild, _, _) =>
        {
            if (idObject != 0 || idChild != 0 || hwnd == 0) return; // whole windows only
            if (ev == Show && (Native.GetAncestor(hwnd, 2) != hwnd || !WindowsWindowTracker.IsEveWindow(hwnd))) return;
            changed(hwnd);
        };
        foreach (var (min, max) in new[] { (Foreground, Foreground), (MinimizeStart, MinimizeEnd), (Destroy, Show), (NameChange, NameChange) })
        {
            var h = Native.SetWinEventHook(min, max, 0, _proc, 0, 0, 2 /* OUTOFCONTEXT | SKIPOWNPROCESS */);
            if (h != 0) _hooks.Add(h);
        }
    }

    public void Dispose()
    {
        foreach (var h in _hooks) Native.UnhookWinEvent(h);
        _hooks.Clear();
    }
}
