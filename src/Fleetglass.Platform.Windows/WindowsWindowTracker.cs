using System.Diagnostics;
using Fleetglass.Core;

namespace Fleetglass.Platform.Windows;

/// <summary>Finds EVE client windows (process exefile.exe, title "EVE - name").</summary>
public static class WindowsWindowTracker
{
    // shortcut: snapshot by EnumWindows, the app polls it; replace with SetWinEventHook in phase 1b.
    public static IReadOnlyList<EveClient> FindClients()
    {
        var eve = Process.GetProcessesByName("exefile").Select(p => (uint)p.Id).ToHashSet();
        var found = new List<EveClient>();
        if (eve.Count == 0) return found;
        Native.EnumWindows((hWnd, _) =>
        {
            Native.GetWindowThreadProcessId(hWnd, out var pid);
            if (eve.Contains(pid) && Native.IsWindowVisible(hWnd)
                && EveClient.CharacterFromTitle(GetTitle(hWnd)) is { } name)
                found.Add(new EveClient(hWnd, name));
            return true;
        }, 0);
        return found.OrderBy(c => c.CharacterName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    static string GetTitle(nint hWnd)
    {
        var buf = new char[Native.GetWindowTextLength(hWnd) + 1];
        return new string(buf, 0, Native.GetWindowText(hWnd, buf, buf.Length));
    }

    public static bool IsAlive(nint hWnd) => Native.IsWindow(hWnd);
}
