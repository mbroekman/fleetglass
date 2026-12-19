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
            // Windows only lets the process that sent the last input take the foreground. An all-zero mouse input (no
            // movement, no buttons) counts. Never send a key here: the EVE clients receive it, and a client that thinks Alt
            // is held can draw a selection box instead of rotating the camera (TASK-12).
            Native.SendInput(1, new Native.INPUT[1], System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>());
            Native.SetForegroundWindow(hWnd);
        }
        // Clients set to always maximize can come back restored under load; fix that up.
        if (maximize && !Native.IsZoomed(hWnd)) Native.ShowWindowAsync(hWnd, Native.SW_MAXIMIZE);
    }
}
