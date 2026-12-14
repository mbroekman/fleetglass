namespace Fleetglass.Platform.Windows;

public static class WindowActivator
{
    /// <summary>Bring a client to the foreground, restoring it if minimized.</summary>
    public static bool Activate(nint hWnd)
    {
        if (Native.IsIconic(hWnd)) Native.ShowWindow(hWnd, Native.SW_RESTORE);
        if (Native.SetForegroundWindow(hWnd) && Native.GetForegroundWindow() == hWnd) return true;

        // Windows only lets the process that received the last input take the foreground;
        // a synthetic Alt tap counts as that input (same trick AutoHotkey uses).
        const ushort VK_MENU = 0x12;
        const uint KEYUP = 0x2;
        var inputs = new[]
        {
            new Native.INPUT { type = 1, ki = new Native.KEYBDINPUT { wVk = VK_MENU } },
            new Native.INPUT { type = 1, ki = new Native.KEYBDINPUT { wVk = VK_MENU, dwFlags = KEYUP } },
        };
        Native.SendInput(2, inputs, System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>());
        return Native.SetForegroundWindow(hWnd);
    }
}
