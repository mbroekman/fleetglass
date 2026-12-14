using Fleetglass.Core;

namespace Fleetglass.Platform.Windows;

/// <summary>
/// Global hotkeys through low-level keyboard and mouse hooks on a dedicated thread. Unlike RegisterHotKey this lets
/// a hotkey depend on a condition (e.g. "only while EVE has focus"): when no binding fires, the key passes through
/// untouched. Conditions run on the hook thread and must be fast and thread-safe; actions are handed to
/// <c>post</c> (the UI dispatcher).
/// </summary>
public sealed class InputHook : IDisposable
{
    public sealed record Binding(Hotkey Hotkey, Func<bool> IsActive, Action Action, bool WorksWhileSuspended = false);

    readonly Action<Action> _post;
    readonly Thread _thread;
    readonly Native.HookProc _kbProc, _mouseProc; // kept alive for the native callbacks
    readonly HashSet<string> _down = new(StringComparer.Ordinal);
    readonly HashSet<string> _suppressed = new(StringComparer.Ordinal);
    volatile Binding[] _bindings = [];
    uint _threadId;
    nint _kbHook, _mouseHook;

    /// <summary>When true only bindings with <see cref="Binding.WorksWhileSuspended"/> fire.</summary>
    public volatile bool Suspended;

    public InputHook(Action<Action> post)
    {
        _post = post;
        _kbProc = KeyboardProc;
        _mouseProc = MouseProc;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            _threadId = Native.GetCurrentThreadId();
            var mod = Native.GetModuleHandle(null);
            _kbHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _kbProc, mod, 0);
            _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, mod, 0);
            ready.Set();
            while (Native.GetMessage(out _, 0, 0, 0) > 0) { }
            Native.UnhookWindowsHookEx(_kbHook);
            Native.UnhookWindowsHookEx(_mouseHook);
        }) { IsBackground = true, Name = "Fleetglass input hook" };
        _thread.Start();
        ready.Wait();
    }

    /// <summary>Replace all bindings. Combinations with a held prefix key are tried first.</summary>
    public void SetBindings(IEnumerable<Binding> bindings) =>
        _bindings = bindings.Where(b => VirtualKeys.Exists(b.Hotkey.Key)).OrderBy(b => b.Hotkey.Prefix is null).ToArray();

    nint KeyboardProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var k = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            const uint injected = 0x10, extended = 0x1;
            if ((k.flags & injected) == 0 && VirtualKeys.NameOf(k.vkCode, (k.flags & extended) != 0) is { } name)
            {
                var msg = (uint)wParam;
                var isDown = msg is 0x100 or 0x104; // WM_KEYDOWN / WM_SYSKEYDOWN
                if (Handle(name, isDown, isRepeatable: true)) return 1;
            }
        }
        return Native.CallNextHookEx(_kbHook, code, wParam, lParam);
    }

    nint MouseProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var m = System.Runtime.InteropServices.Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
            if ((m.flags & 0x1) == 0) // not injected
            {
                var hi = (short)(m.mouseData >> 16);
                (string? name, bool down) = (uint)wParam switch
                {
                    0x201 => ("LButton", true), 0x202 => ("LButton", false),
                    0x204 => ("RButton", true), 0x205 => ("RButton", false),
                    0x207 => ("MButton", true), 0x208 => ("MButton", false),
                    0x20B => (hi == 1 ? "XButton1" : "XButton2", true),
                    0x20C => (hi == 1 ? "XButton1" : "XButton2", false),
                    0x20A => (hi > 0 ? "WheelUp" : "WheelDown", true),
                    0x20E => (hi > 0 ? "WheelRight" : "WheelLeft", true),
                    _ => (null, false),
                };
                if (name is not null)
                {
                    var wheel = name.StartsWith("Wheel", StringComparison.Ordinal);
                    var handled = Handle(name, down, isRepeatable: false);
                    if (wheel) _down.Remove(name); // a wheel notch has no "up"
                    if (handled) return 1;
                }
            }
        }
        return Native.CallNextHookEx(_mouseHook, code, wParam, lParam);
    }

    /// <returns>True when the event must be swallowed.</returns>
    bool Handle(string key, bool isDown, bool isRepeatable)
    {
        if (!isDown)
        {
            _down.Remove(key);
            return _suppressed.Remove(key); // swallow the release of a key whose press fired a hotkey
        }
        if (!_down.Add(key)) return isRepeatable && _suppressed.Contains(key); // auto-repeat: no second fire

        var mods = CurrentModifiers();
        foreach (var b in _bindings)
        {
            var hk = b.Hotkey;
            if (!string.Equals(hk.Key, key, StringComparison.OrdinalIgnoreCase) || hk.Modifiers != mods) continue;
            if (hk.Prefix is not null && !_down.Contains(hk.Prefix)) continue;
            if (Suspended && !b.WorksWhileSuspended) continue;
            bool active;
            try { active = b.IsActive(); } catch { active = false; }
            if (!active) continue;
            _suppressed.Add(key);
            _post(b.Action);
            return true;
        }
        return false;
    }

    static KeyModifiers CurrentModifiers()
    {
        static bool Down(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
        var m = KeyModifiers.None;
        if (Down(0x11)) m |= KeyModifiers.Ctrl;
        if (Down(0x12)) m |= KeyModifiers.Alt;
        if (Down(0x10)) m |= KeyModifiers.Shift;
        if (Down(0x5B) || Down(0x5C)) m |= KeyModifiers.Win;
        return m;
    }

    public void Dispose()
    {
        Native.PostThreadMessage(_threadId, Native.WM_QUIT, 0, 0);
        _thread.Join(1000);
    }
}
