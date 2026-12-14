using System.Collections.Concurrent;
using System.Diagnostics;
using Fleetglass.Core;

namespace Fleetglass.Platform.Windows;

/// <summary>Finds EVE client windows (process exefile.exe). Thread-safe.</summary>
public static class WindowsWindowTracker
{
    static readonly ConcurrentDictionary<uint, bool> EvePids = new();

    public static bool IsEveWindow(nint hWnd)
    {
        Native.GetWindowThreadProcessId(hWnd, out var pid);
        if (pid == 0) return false;
        return EvePids.GetOrAdd(pid, p =>
        {
            try { return string.Equals(Process.GetProcessById((int)p).ProcessName, "exefile", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        });
    }

    /// <summary>All visible top-level EVE windows with their title ("EVE" on the login screen → empty name).</summary>
    public static IReadOnlyList<(nint Handle, string Name)> FindWindows()
    {
        if (EvePids.Count > 64) EvePids.Clear(); // pids get reused; keep the cache small
        var found = new List<(nint, string)>();
        Native.EnumWindows((hWnd, _) =>
        {
            if (Native.IsWindowVisible(hWnd) && IsEveWindow(hWnd))
                found.Add((hWnd, EveClient.CharacterFromTitle(GetTitle(hWnd)) ?? ""));
            return true;
        }, 0);
        return found;
    }

    public static string GetTitle(nint hWnd)
    {
        var buf = new char[Native.GetWindowTextLength(hWnd) + 1];
        return new string(buf, 0, Native.GetWindowText(hWnd, buf, buf.Length));
    }

    public static bool IsAlive(nint hWnd) => Native.IsWindow(hWnd);

    public static nint Foreground => Native.GetForegroundWindow();
}
