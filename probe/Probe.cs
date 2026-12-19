using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class W
{
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint p, out uint v, uint f);
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    public struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public ushort vk; [FieldOffset(12)] public uint kflags; }
    static INPUT Key(ushort vk, bool up) => new() { type = 1, vk = vk, kflags = up ? 2u : 0 };
    public static void Tap(ushort vk) => SendInput(2, [Key(vk, false), Key(vk, true)], 40);
    public static void EmptyMouse() => SendInput(1, [new INPUT()], 40); // type 0 = mouse, everything zero: no move, no button
}

sealed class GameLike : Form
{
    bool _alt; int _gotDown;
    public GameLike(string name) { Text = name; StartPosition = FormStartPosition.Manual; SetBounds(name == "A" ? 50 : 500, 50, 400, 300); }
    protected override void WndProc(ref Message m)
    {
        var vk = (int)m.WParam;
        switch (m.Msg)
        {
            case 0x100 or 0x104: _gotDown = vk; if (vk == 0x12) _alt = true; if (vk != 0x7C) Console.WriteLine($"DOWN {vk:X}{(ContainsFocus ? "" : " unfocused")}"); return;
            case 0x101 or 0x105: if (vk == 0x12) _alt = false; if (vk != 0x7C) Console.WriteLine($"UP {vk:X}{(_gotDown == vk ? "" : " WITHOUT_DOWN")}"); return;
            case 0x112 when (vk & 0xFFF0) == 0xF100: Console.WriteLine("KEYMENU"); return;
            case 0x007: Console.WriteLine(_alt ? "FOCUS_WITH_ALT_STUCK" : "FOCUS"); W.Tap(0x7C); break; // user input arrives in the focused game
            case 0x008: Console.WriteLine(_alt ? "BLUR_WITH_ALT_DOWN" : "BLUR"); break;
        }
        base.WndProc(ref m);
    }
}

static class Probe
{
    [STAThread]
    static void Main(string[] a)
    {
        if (a.Length == 2)
        {
            var f = new GameLike(a[1]); f.Show(); Console.WriteLine($"HWND {f.Handle}");
            while (!f.IsDisposed) { Application.DoEvents(); Thread.Sleep(Random.Shared.Next(1, 60)); } // pumps once per frame, like a game
            return;
        }
        W.SystemParametersInfo(0x2000, 0, out var t, 0);
        Console.WriteLine($"ForegroundLockTimeout={t}");
        for (var i = 0; i < Environment.ProcessorCount * 2; i++) new Thread(() => { while (true) { } }) { IsBackground = true }.Start();
        var methods = new (string, Action<nint>)[]
        {
            ("plain", h => W.SetForegroundWindow(h)),
            ("alt-tap", h => { if (!(W.SetForegroundWindow(h) && W.GetForegroundWindow() == h)) { W.Tap(0x12); W.SetForegroundWindow(h); } }),
            ("vkE8-tap", h => { if (!(W.SetForegroundWindow(h) && W.GetForegroundWindow() == h)) { W.Tap(0xE8); W.SetForegroundWindow(h); } }),
            ("empty-mouse", h => { if (!(W.SetForegroundWindow(h) && W.GetForegroundWindow() == h)) { W.EmptyMouse(); W.SetForegroundWindow(h); } }),
            ("WindowActivator", h => Fleetglass.Platform.Windows.WindowActivator.Activate(h)),
        };
        foreach (var (name, activate) in methods)
        {
            var log = new List<string>();
            var (pa, ha) = Start("A", log); var (pb, hb) = Start("B", log);
            Thread.Sleep(1500);
            lock (log) log.Clear();
            int ok = 0, tries = 0;
            for (var i = 0; i < 300; i++)
            {
                var target = W.GetForegroundWindow() == ha ? hb : ha;
                tries++; activate(target); Thread.Sleep(120);
                if (W.GetForegroundWindow() == target) ok++;
            }
            pa.Kill(); pb.Kill(); Thread.Sleep(300);
            lock (log) Console.WriteLine($"{name,-16} switched {ok}/{tries}  " + string.Join("  ", log.GroupBy(x => x).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}")));
        }
    }

    static (Process, nint) Start(string n, List<string> log)
    {
        var p = Process.Start(new ProcessStartInfo("dotnet", [typeof(Probe).Assembly.Location, "window", n]) { RedirectStandardOutput = true })!;
        var hwnd = new TaskCompletionSource<nint>();
        p.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not { } d) return;
            if (d.StartsWith("HWND")) hwnd.TrySetResult(nint.Parse(d.Split(' ')[1]));
            else lock (log) log.Add(d);
        };
        p.BeginOutputReadLine();
        return (p, hwnd.Task.WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult());
    }
}
