namespace Fleetglass.Platform.Windows;

public static class WindowActivator
{
    /// <summary>Bring a client to the foreground; restore (or maximize) it if minimized.</summary>
    public static void Activate(nint hWnd, bool maximize = false)
    {
        if (Native.IsIconic(hWnd))
        {
            Native.ShowWindowAsync(hWnd, maximize ? Native.SW_MAXIMIZE : Native.SW_RESTORE);
        }
        if (!(Native.SetForegroundWindow(hWnd) && Native.GetForegroundWindow() == hWnd))
        {
            // Windows only lets the process that received the last input take the foreground;
            // a synthetic Alt tap lifts that lock (same trick AutoHotkey uses).
            const ushort VK_MENU = 0x12;
            const uint KEYUP = 0x2;
            var inputs = new[]
            {
                new Native.INPUT { type = 1, ki = new Native.KEYBDINPUT { wVk = VK_MENU } },
                new Native.INPUT { type = 1, ki = new Native.KEYBDINPUT { wVk = VK_MENU, dwFlags = KEYUP } },
            };
            Native.SendInput(2, inputs, System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>());
            Native.SetForegroundWindow(hWnd);
        }
        // Clients set to always maximize can come back restored under load; fix that up.
        if (maximize && !Native.IsZoomed(hWnd)) Native.ShowWindowAsync(hWnd, Native.SW_MAXIMIZE);
    }
}
