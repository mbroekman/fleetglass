using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Fleetglass.Core;
using Fleetglass.Platform.Windows;

namespace Fleetglass.App;

/// <summary>Spike control window: lists detected clients and owns the thumbnails and hotkeys.</summary>
public sealed class ControlWindow : Window
{
    readonly Dictionary<nint, ThumbnailWindow> _thumbs = new();
    readonly TextBlock _status = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    IReadOnlyList<EveClient> _clients = [];
    readonly HotkeyService _hotkeys;

    public ControlWindow()
    {
        Title = "Fleetglass (spike)";
        Width = 360;
        Height = 260;

        // Ctrl+Alt+1..9 activates the Nth client (sorted by character name).
        _hotkeys = new HotkeyService(Enumerable.Range(1, 9).Select(n =>
            (HotkeyService.Mods.Ctrl | HotkeyService.Mods.Alt, (uint)('0' + n), (Action)(() => ActivateNth(n)))));

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = "Ctrl+Alt+1..9 = client 1..9 · klik = activeren · Ctrl+slepen = verplaatsen", TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                _status,
            },
        };

        _timer.Tick += (_, _) => Refresh();
        Opened += (_, _) => { Refresh(); _timer.Start(); };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _hotkeys.Dispose();
            foreach (var t in _thumbs.Values) t.Close();
        };
    }

    void ActivateNth(int n)
    {
        var clients = _clients; // read once: written on the UI thread, read here on the hotkey thread
        if (n <= clients.Count) WindowActivator.Activate(clients[n - 1].Handle);
    }

    void Refresh()
    {
        _clients = WindowsWindowTracker.FindClients();
        var live = _clients.Select(c => c.Handle).ToHashSet();

        foreach (var gone in _thumbs.Keys.Where(h => !live.Contains(h)).ToList())
        {
            _thumbs[gone].Close();
            _thumbs.Remove(gone);
        }
        for (var i = 0; i < _clients.Count; i++)
        {
            var c = _clients[i];
            if (_thumbs.ContainsKey(c.Handle)) continue;
            var w = new ThumbnailWindow(c, new PixelPoint(20 + i * 270, 20));
            _thumbs[c.Handle] = w;
            w.Show();
        }

        var failed = _hotkeys.Failed.Count > 0 ? $"\n{_hotkeys.Failed.Count} hotkey(s) bezet door een andere app." : "";
        _status.Text = _clients.Count == 0
            ? "Geen EVE-clients gevonden." + failed
            : string.Join("\n", _clients.Select((c, i) => $"{i + 1}. {c.CharacterName}")) + failed;
    }
}
