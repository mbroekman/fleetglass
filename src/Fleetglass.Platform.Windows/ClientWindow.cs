using Fleetglass.Core;

namespace Fleetglass.Platform.Windows;

/// <summary>Operations on an EVE client window.</summary>
public static class ClientWindow
{
    public static bool IsMinimized(nint h) => Native.IsIconic(h);
    public static bool IsMaximized(nint h) => Native.IsZoomed(h);
    public static void Minimize(nint h) => Native.ShowWindowAsync(h, Native.SW_FORCEMINIMIZE);
    public static void Maximize(nint h) => Native.ShowWindowAsync(h, Native.SW_MAXIMIZE);
    public static void Restore(nint h) => Native.ShowWindowAsync(h, Native.SW_RESTORE);
    public static void RequestMinimize(nint h) => Native.PostMessage(h, Native.WM_SYSCOMMAND, Native.SC_MINIMIZE, 0);
    public static void RequestClose(nint h) => Native.PostMessage(h, Native.WM_SYSCOMMAND, Native.SC_CLOSE, 0);

    public static Rect GetRect(nint h)
    {
        Native.GetWindowRect(h, out var r);
        return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    /// <summary>Position for saving: the screen rect plus whether the window is maximized (as EVE-X-Preview did).
    /// For a minimized window: its restored rect and whether it will restore maximized.</summary>
    public static ClientPlacement GetPlacement(nint h)
    {
        if (IsMinimized(h))
        {
            var wp = new Native.WINDOWPLACEMENT { length = System.Runtime.InteropServices.Marshal.SizeOf<Native.WINDOWPLACEMENT>() };
            Native.GetWindowPlacement(h, ref wp);
            var n = wp.normalPos;
            return new ClientPlacement(n.Left, n.Top, n.Right - n.Left, n.Bottom - n.Top, (wp.flags & 2 /* WPF_RESTORETOMAXIMIZED */) != 0);
        }
        var r = GetRect(h);
        return new ClientPlacement(r.X, r.Y, r.Width, r.Height, IsMaximized(h));
    }

    /// <summary>Move the window's restored position to <paramref name="p"/>, then maximize or show it as saved.</summary>
    public static void ApplyPlacement(nint h, ClientPlacement p)
    {
        var wp = new Native.WINDOWPLACEMENT { length = System.Runtime.InteropServices.Marshal.SizeOf<Native.WINDOWPLACEMENT>() };
        Native.GetWindowPlacement(h, ref wp);
        wp.normalPos = new Native.RECT { Left = p.X, Top = p.Y, Right = p.X + p.Width, Bottom = p.Y + p.Height };
        wp.showCmd = p.IsMaximized ? Native.SW_MAXIMIZE : Native.SW_SHOWNOACTIVATE;
        Native.SetWindowPlacement(h, ref wp);
    }
}
