using System.Collections.Immutable;
using Avalonia.Threading;
using Fleetglass.Core;
using Fleetglass.Platform.Windows;

namespace Fleetglass.App;

/// <summary>
/// Owns the thumbnails, hotkeys and client handling for the active profile. Runs on the UI thread, except the
/// hotkey conditions, which read only the immutable snapshots below.
/// </summary>
public sealed class FleetController : IDisposable
{
    sealed class Client(nint handle, string name, ThumbnailView view)
    {
        public nint Handle { get; } = handle;
        public string Name { get; set; } = name; // "" on the login screen
        public ThumbnailView View { get; } = view;
    }

    readonly SettingsStore _store;
    readonly Dictionary<nint, Client> _clients = new();
    readonly InputHook _hook;
    readonly WindowEvents _events;
    readonly DispatcherTimer _soon, _safety, _save, _hideCheck, _minimize;
    nint _activeBorder;
    nint _minimizeTarget;
    Dictionary<nint, Rect>? _dragStart;
    DateTime _lastOthersResize;

    // read by hotkey conditions on the hook thread
    volatile ImmutableDictionary<string, nint> _byName = ImmutableDictionary<string, nint>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);
    volatile bool _globalHotkeys;
    public nint SettingsWindowHandle { get; set; }

    public FleetglassSettings Settings { get; private set; }
    Profile P => Settings.ActiveProfile;
    GlobalSettings G => Settings.Global;

    public event Action? StateChanged; // suspend toggled / profile switched: refresh tray

    public FleetController(SettingsStore store, FleetglassSettings settings)
    {
        _store = store;
        Settings = settings;
        _hook = new InputHook(a => Dispatcher.UIThread.Post(a));
        _soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        _soon.Tick += (_, _) => { _soon.Stop(); Refresh(); };
        _safety = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _safety.Tick += (_, _) => Refresh();
        _save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _save.Tick += (_, _) => { _save.Stop(); SaveNow(); };
        _hideCheck = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _hideCheck.Tick += (_, _) => { _hideCheck.Stop(); UpdateVisibility(); };
        _minimize = new DispatcherTimer();
        _minimize.Tick += (_, _) => { _minimize.Stop(); MinimizeInactive(); };
        _events = new WindowEvents(_ => { if (!_soon.IsEnabled) _soon.Start(); });
        ApplySettings();
        _safety.Start();
    }

    public bool Suspended => _hook.Suspended;

    public void ToggleSuspend()
    {
        _hook.Suspended = !_hook.Suspended;
        Toast.Show(_hook.Suspended ? "Hotkeys are paused." : "Hotkeys are active again.", _hook.Suspended ? Toast.Kind.Warn : Toast.Kind.Ok, 1800);
        StateChanged?.Invoke();
    }

    /// <summary>Re-read everything from <see cref="Settings"/>: styles, sizes, visibility and hotkeys.</summary>
    public void ApplySettings()
    {
        _globalHotkeys = G.GlobalHotkeys;
        foreach (var c in _clients.Values)
        {
            c.View.MinimumSize = G.ThumbnailMinimumSize;
            c.View.Apply(StyleFor(c, c.Handle == _activeBorder));
        }
        Refresh();
        BindHotkeys();
    }

    public void SwitchProfile(string name)
    {
        if (!Settings.Profiles.ContainsKey(name) || string.Equals(name, G.LastUsedProfile, StringComparison.OrdinalIgnoreCase)) return;
        SaveThumbnailPositions();
        G.LastUsedProfile = name;
        foreach (var c in _clients.Values) c.View.Dispose();
        _clients.Clear();
        _activeBorder = 0;
        ApplySettings();
        SaveSoon();
        StateChanged?.Invoke();
    }

    /// <summary>Replace all settings (after an import) and rebuild.</summary>
    public void ReplaceSettings(FleetglassSettings settings)
    {
        foreach (var c in _clients.Values) c.View.Dispose();
        _clients.Clear();
        _activeBorder = 0;
        Settings = settings;
        ApplySettings();
        SaveNow();
        StateChanged?.Invoke();
    }

    void Refresh()
    {
        var windows = WindowsWindowTracker.FindWindows();
        var live = windows.Select(w => w.Handle).ToHashSet();
        foreach (var gone in _clients.Keys.Where(h => !live.Contains(h)).ToList())
        {
            _clients[gone].View.Dispose();
            _clients.Remove(gone);
            if (_activeBorder == gone) _activeBorder = 0;
        }

        var namesChanged = false;
        foreach (var (h, name) in windows)
        {
            if (!_clients.TryGetValue(h, out var c)) { Create(h, name); namesChanged = true; }
            else if (c.Name != name) { Rename(c, name); namesChanged = true; }
        }

        var byName = _clients.Values.Where(c => c.Name.Length > 0)
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToImmutableDictionary(g => g.Key, g => g.First().Handle, StringComparer.OrdinalIgnoreCase);
        if (namesChanged || byName.Count != _byName.Count) _byName = byName;

        UpdateVisibility();
        UpdateActiveBorder();
    }

    void Create(nint h, string name)
    {
        if (name.Length > 0) RestoreClientPosition(h, name);
        var bounds = name.Length > 0 && P.ThumbnailPositions.TryGetValue(name, out var r) ? r : G.ThumbnailStartLocation;
        ThumbnailView view;
        try { view = new ThumbnailView(h, bounds, StyleFor(name, false)) { MinimumSize = G.ThumbnailMinimumSize }; }
        catch (Exception ex) { Log.Error($"Thumbnail for '{name}'", ex); return; }
        var c = new Client(h, name, view);
        view.Clicked += _ => { if (WindowsWindowTracker.Foreground != c.Handle) Activate(c.Handle); };
        view.CtrlClicked += _ => ClientWindow.RequestMinimize(c.Handle);
        view.Moving += (v, dx, dy, all) => OnMoving(v, dx, dy, all);
        view.Resizing += (v, w, hh, all) => OnResizing(v, w, hh, all);
        view.DragEnded += OnDragEnded;
        _clients[h] = c;
    }

    void Rename(Client c, string name)
    {
        c.Name = name;
        if (name.Length > 0)
        {
            RestoreClientPosition(c.Handle, name);
            if (P.ThumbnailPositions.TryGetValue(name, out var r)) c.View.SetBounds(r);
        }
        c.View.Apply(StyleFor(c, c.Handle == _activeBorder));
    }

    ThumbnailStyle StyleFor(Client c, bool active) => StyleFor(c.Name, active);

    ThumbnailStyle StyleFor(string name, bool active)
    {
        var t = P.Thumbnails;
        var custom = P.CustomColorsActive && name.Length > 0 && P.CustomColors.TryGetValue(name, out var cc) ? cc : null;
        string? border = null;
        var thick = 0;
        if (active && t.ShowActiveBorder) { border = custom?.ActiveBorder ?? t.ActiveBorderColor; thick = t.ActiveBorderThickness; }
        else if (t.ShowInactiveBorders) { border = custom?.InactiveBorder ?? t.InactiveBorderColor; thick = t.InactiveBorderThickness; }
        return new ThumbnailStyle(
            Valid(G.ThumbnailBackgroundColor, "#57504E"), border is null ? null : Valid(border, "#E36A0D"), Math.Max(0, thick),
            t.Opacity, t.AlwaysOnTop, t.ShowTextOverlay, name, Valid(custom?.Text ?? t.TextColor, "#FAC57A"),
            t.TextFont, Math.Max(6, t.TextSize), t.TextMarginX, t.TextMarginY);

        static string Valid(string c, string fallback) =>
            c.Length == 7 && c[0] == '#' && c.Skip(1).All(Uri.IsHexDigit) ? c : fallback;
    }

    bool ForegroundIsEveClient(out nint fg)
    {
        fg = WindowsWindowTracker.Foreground;
        return _clients.ContainsKey(fg) && !ClientWindow.IsMinimized(fg);
    }

    void UpdateVisibility()
    {
        var eveFocused = ForegroundIsEveClient(out _);
        var hideAll = P.Thumbnails.HideOnLostFocus && !eveFocused;
        if (hideAll && !_hideCheck.IsEnabled && _clients.Values.Any(c => c.View.IsVisible && c.Name.Length > 0))
        {
            _hideCheck.Start(); // hide after a short delay so switching between clients does not flicker
            return;
        }
        foreach (var c in _clients.Values)
        {
            var hidden = c.Name.Length > 0 && (P.HiddenThumbnails.Contains(c.Name) || hideAll);
            c.View.SetVisible(!hidden);
        }
    }

    void UpdateActiveBorder()
    {
        if (!ForegroundIsEveClient(out var fg) || fg == _activeBorder) return;
        if (_clients.TryGetValue(_activeBorder, out var prev)) prev.View.Apply(StyleFor(prev, false));
        var c = _clients[fg];
        c.View.Apply(StyleFor(c, true));
        c.View.BringToTop();
        _activeBorder = fg;
    }

    public void Activate(nint h)
    {
        if (!_clients.TryGetValue(h, out var c)) return;
        var maximize = P.Client.AlwaysMaximize
            || (P.Client.TrackClientPositions && P.ClientPositions.TryGetValue(c.Name, out var cp) && cp.IsMaximized);
        WindowActivator.Activate(h, maximize);
        if (P.Client.MinimizeInactiveClients)
        {
            _minimizeTarget = h;
            _minimize.Interval = TimeSpan.FromMilliseconds(Math.Max(50, G.MinimizeDelayMs));
            _minimize.Stop();
            _minimize.Start();
        }
    }

    void ActivateByName(string name)
    {
        if (_byName.TryGetValue(name, out var h)) Activate(h);
    }

    void MinimizeInactive()
    {
        var fg = WindowsWindowTracker.Foreground;
        var keep = P.Client.DontMinimizeClients.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var c in _clients.Values)
            if (c.Handle != _minimizeTarget && c.Handle != fg && c.Name.Length > 0 && !keep.Contains(c.Name))
                ClientWindow.Minimize(c.Handle);
    }

    void RestoreClientPosition(nint h, string name)
    {
        if (P.Client.TrackClientPositions && P.ClientPositions.TryGetValue(name, out var p))
            ClientWindow.ApplyPlacement(h, p);
    }

    public void SaveClientPositions()
    {
        foreach (var c in _clients.Values.Where(c => c.Name.Length > 0))
            P.ClientPositions[c.Name] = ClientWindow.GetPlacement(c.Handle);
        SaveSoon();
    }

    public void SaveThumbnailPositions()
    {
        foreach (var c in _clients.Values.Where(c => c.Name.Length > 0))
            P.ThumbnailPositions[c.Name] = c.View.Bounds;
        SaveSoon();
    }

    public void ArrangeThumbnails()
    {
        var thumbs = GridLayout.ScreenOrder(_clients.Values.Where(c => c.Name.Length > 0 && c.View.IsVisible), c => c.View.Bounds);
        if (thumbs.Count == 0) { Toast.Show("There are no client thumbnails to arrange."); return; }
        var t = P.Thumbnails;
        var rects = GridLayout.Arrange(thumbs.Select(c => c.View.Bounds).ToList(), t.ArrangePerRow, t.ArrangeWidth, t.ArrangeHeight, t.ArrangeGap);
        for (var i = 0; i < thumbs.Count; i++) thumbs[i].View.SetBounds(rects[i]);
        SaveThumbnailPositions();
        Toast.Show($"{thumbs.Count} thumbnails arranged, {Math.Max(1, t.ArrangePerRow)} per row.", Toast.Kind.Ok);
    }

    public int ClientCount => _clients.Count;

    public void CloseAllClients()
    {
        foreach (var h in _clients.Keys.ToList()) ClientWindow.RequestClose(h);
    }

    /// <summary>Characters known to the active profile (running, positioned or with a hotkey), for the settings window.</summary>
    public IReadOnlyList<string> KnownCharacters() =>
        _clients.Values.Select(c => c.Name).Concat(P.ThumbnailPositions.Keys).Concat(P.Hotkeys.Keys)
            .Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();

    // --- dragging -----------------------------------------------------------------------------------------------

    void OnMoving(ThumbnailView v, int dx, int dy, bool all)
    {
        if (!all) return;
        _dragStart ??= _clients.Values.Where(c => c.View != v).ToDictionary(c => c.Handle, c => c.View.Bounds);
        foreach (var c in _clients.Values)
            if (_dragStart.TryGetValue(c.Handle, out var r)) c.View.SetBounds(r with { X = r.X + dx, Y = r.Y + dy });
    }

    void OnResizing(ThumbnailView v, int w, int h, bool all)
    {
        if (!all || DateTime.UtcNow - _lastOthersResize < TimeSpan.FromMilliseconds(100)) return;
        _lastOthersResize = DateTime.UtcNow;
        ResizeOthers(v, w, h);
    }

    void ResizeOthers(ThumbnailView v, int w, int h)
    {
        foreach (var c in _clients.Values.Where(c => c.View != v)) c.View.SetBounds(c.View.Bounds with { Width = w, Height = h });
    }

    void OnDragEnded(ThumbnailView v)
    {
        var movedAll = _dragStart is not null;
        _dragStart = null;
        // finish a throttled "resize all" with the final size
        var b = v.Bounds;
        if (_clients.Values.Any(c => c.View != v && c.View.Bounds.Width != b.Width) && _lastOthersResize > DateTime.UtcNow.AddSeconds(-2))
            ResizeOthers(v, b.Width, b.Height);
        _lastOthersResize = default;
        if (G.ThumbnailSnap && !movedAll
            && GridLayout.Snap(b, _clients.Values.Where(c => c.View != v && c.View.IsVisible).Select(c => c.View.Bounds), G.ThumbnailSnapDistance) is { } snapped)
            v.SetBounds(snapped);
        SaveThumbnailPositions();
    }

    // --- hotkeys --------------------------------------------------------------------------------------------------

    void BindHotkeys()
    {
        bool Allowed()
        {
            var fg = WindowsWindowTracker.Foreground;
            if (fg != 0 && fg == SettingsWindowHandle) return false;
            return _globalHotkeys || WindowsWindowTracker.IsEveWindow(fg);
        }

        var bindings = new List<InputHook.Binding>();
        foreach (var (name, hk) in P.Hotkeys)
        {
            var n = name;
            bindings.Add(new(hk, () => _byName.ContainsKey(n) && Allowed(), () => ActivateByName(n)));
        }
        foreach (var (_, g) in P.HotkeyGroups)
        {
            var group = g;
            bool AnyRunning() => group.Characters.Any(_byName.ContainsKey);
            if (g.Forwards is { } f) bindings.Add(new(f, () => AnyRunning() && Allowed(), () => Cycle(group, true)));
            if (g.Backwards is { } b) bindings.Add(new(b, () => AnyRunning() && Allowed(), () => Cycle(group, false)));
        }
        if (G.SuspendHotkey is { } s) bindings.Add(new(s, () => !_byName.IsEmpty, ToggleSuspend, WorksWhileSuspended: true));
        _hook.SetBindings(bindings);
    }

    void Cycle(HotkeyGroup group, bool forwards)
    {
        IReadOnlyList<string> order = group.Characters;
        if (P.Thumbnails.CycleInScreenOrder)
        {
            var rects = _clients.Values.Where(c => c.Name.Length > 0 && c.View.IsVisible)
                .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().View.Bounds, StringComparer.OrdinalIgnoreCase);
            order = GridLayout.ScreenOrderedNames(group.Characters, rects);
        }
        var active = _clients.TryGetValue(WindowsWindowTracker.Foreground, out var fc) ? fc.Name : null;
        if (GridLayout.Cycle(order, active, forwards, _byName.ContainsKey) is { } next) ActivateByName(next);
    }

    // --- persistence ----------------------------------------------------------------------------------------------

    public void SaveSoon() { _save.Stop(); _save.Start(); }

    public void SaveNow()
    {
        try { _store.Save(Settings); }
        catch (Exception ex) { Log.Error("Saving settings", ex); Toast.Show("Settings could not be saved: " + ex.Message, Toast.Kind.Warn, 6000); }
    }

    public void Dispose()
    {
        SaveThumbnailPositions();
        SaveNow();
        foreach (var t in new[] { _soon, _safety, _save, _hideCheck, _minimize }) t.Stop();
        _events.Dispose();
        _hook.Dispose();
        foreach (var c in _clients.Values) c.View.Dispose();
        _clients.Clear();
    }
}
