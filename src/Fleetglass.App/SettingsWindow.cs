using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Fleetglass.Core;

namespace Fleetglass.App;

/// <summary>
/// All settings in one window. Every change is applied live and saved shortly after. Built in code: the window is
/// a long list of simple fields, and a builder per field type keeps it short.
/// </summary>
public sealed class SettingsWindow : Window
{
    readonly FleetController _fleet;
    readonly Action _checkForUpdates;
    string? _report;
    int _tab;

    FleetglassSettings S => _fleet.Settings;
    GlobalSettings G => S.Global;
    Profile P => S.ActiveProfile;

    public SettingsWindow(FleetController fleet, string? report, Action checkForUpdates)
    {
        _fleet = fleet;
        _checkForUpdates = checkForUpdates;
        _report = report;
        Title = "Fleetglass - Settings";
        Width = 820;
        Height = 720;
        MinWidth = 640;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Rebuild();
    }

    void Changed()
    {
        _fleet.ApplySettings();
        _fleet.SaveSoon();
    }

    void Rebuild()
    {
        var tabs = new TabControl
        {
            Margin = new Thickness(8),
            ItemsSource = new[]
            {
                Tab("General", GeneralTab()),
                Tab($"Profile: {G.LastUsedProfile}", ProfileTab()),
                Tab("Hotkeys", HotkeysTab()),
                Tab("Groups", GroupsTab()),
                Tab("Colors", ColorsTab()),
                Tab("Visibility", VisibilityTab()),
            },
            SelectedIndex = _tab,
        };
        tabs.SelectionChanged += (_, _) => _tab = tabs.SelectedIndex;
        Content = tabs;
    }

    static TabItem Tab(string header, Control content) =>
        new() { Header = header, FontSize = 15, Content = new ScrollViewer { Content = new Border { Padding = new Thickness(12), Child = content } } };

    // --- tabs -------------------------------------------------------------------------------------------------

    Control GeneralTab()
    {
        var p = Panel();
        if (_report is not null)
            p.Children.Add(new Border
            {
                Background = Brush.Parse("#1F2A37"), Padding = new Thickness(12), CornerRadius = new CornerRadius(6),
                Child = new SelectableTextBlock { Text = _report, TextWrapping = TextWrapping.Wrap },
            });

        p.Children.Add(Header("Hotkeys"));
        p.Children.Add(Row("Hotkeys work", Choice(["Everywhere (global)", "Only while an EVE client has focus"], G.GlobalHotkeys ? 0 : 1, i => G.GlobalHotkeys = i == 0)));
        p.Children.Add(Row("Pause hotkeys hotkey", HotkeyBox(G.SuspendHotkey, h => G.SuspendHotkey = h)));
        p.Children.Add(Hint("Hotkeys use AutoHotkey notation, as in EVE-X-Preview: ^ Ctrl, ! Alt, + Shift, # Win, e.g. ^!1, F5, XButton1 & 1."));

        p.Children.Add(Header("Thumbnails"));
        p.Children.Add(Row("Background color", ColorBox(G.ThumbnailBackgroundColor, v => G.ThumbnailBackgroundColor = v)));
        p.Children.Add(Row("Snap to other thumbnails", Check(G.ThumbnailSnap, v => G.ThumbnailSnap = v)));
        p.Children.Add(Row("Snap distance (px)", Number(G.ThumbnailSnapDistance, 0, 200, v => G.ThumbnailSnapDistance = v)));
        p.Children.Add(Row("Minimum size (w × h)", Pair(
            Number(G.ThumbnailMinimumSize.Width, 20, 2000, v => G.ThumbnailMinimumSize = G.ThumbnailMinimumSize with { Width = v }),
            Number(G.ThumbnailMinimumSize.Height, 20, 2000, v => G.ThumbnailMinimumSize = G.ThumbnailMinimumSize with { Height = v }))));
        var sl = G.ThumbnailStartLocation;
        p.Children.Add(Row("New thumbnail at (x, y)", Pair(
            Number(sl.X, -20000, 20000, v => G.ThumbnailStartLocation = G.ThumbnailStartLocation with { X = v }),
            Number(sl.Y, -20000, 20000, v => G.ThumbnailStartLocation = G.ThumbnailStartLocation with { Y = v }))));
        p.Children.Add(Row("New thumbnail size (w × h)", Pair(
            Number(sl.Width, 20, 4000, v => G.ThumbnailStartLocation = G.ThumbnailStartLocation with { Width = v }),
            Number(sl.Height, 20, 4000, v => G.ThumbnailStartLocation = G.ThumbnailStartLocation with { Height = v }))));

        p.Children.Add(Header("Clients"));
        p.Children.Add(Row("Minimize delay (ms)", Number(G.MinimizeDelayMs, 50, 5000, v => G.MinimizeDelayMs = v)));

        p.Children.Add(Header("Updates"));
        p.Children.Add(Row("Check for updates automatically", Check(G.Updates.CheckAutomatically, v => G.Updates.CheckAutomatically = v)));
        p.Children.Add(Row("Include beta versions", Check(G.Updates.IncludePrereleases, v => G.Updates.IncludePrereleases = v)));
        var check = new Button { Content = "Check now" };
        check.Click += (_, _) => _checkForUpdates();
        p.Children.Add(Row($"Version {Updater.CurrentVersion}", check));

        p.Children.Add(Header("Maintenance"));
        var import = new Button { Content = "Import EVE-X-Preview settings…" };
        import.Click += async (_, _) => await ImportAsync();
        var logs = new Button { Content = "Open settings and log folder" };
        logs.Click += (_, _) => Process.Start(new ProcessStartInfo(SettingsStore.Default().Directory) { UseShellExecute = true });
        p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { import, logs } });
        p.Children.Add(Hint("Importing replaces all Fleetglass settings. The current settings are backed up first."));
        return p;
    }

    Control ProfileTab()
    {
        var p = Panel();
        var t = P.Thumbnails;
        var c = P.Client;

        var names = S.Profiles.Keys.ToList();
        var pick = Choice(names, names.FindIndex(n => string.Equals(n, G.LastUsedProfile, StringComparison.OrdinalIgnoreCase)), i =>
        {
            _fleet.SwitchProfile(names[i]);
        }, apply: false);
        pick.SelectionChanged += (_, _) => Rebuild();
        var newName = new TextBox { PlaceholderText = "Profile name", Width = 180 };
        var copy = new Button { Content = "Copy as new" };
        copy.Click += (_, _) => ProfileOp(newName.Text, n =>
        {
            S.Profiles[n] = JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(P, SettingsStore.Json), SettingsStore.Json)!;
            S.RestoreComparers();
            _fleet.SwitchProfile(n);
        });
        var rename = new Button { Content = "Rename" };
        rename.Click += (_, _) => ProfileOp(newName.Text, n =>
        {
            var old = G.LastUsedProfile;
            S.Profiles[n] = P;
            S.Profiles.Remove(old);
            G.LastUsedProfile = n;
            Changed();
        });
        var delete = new Button { Content = "Delete" };
        delete.Click += (_, _) =>
        {
            if (S.Profiles.Count < 2) return;
            var old = G.LastUsedProfile;
            _fleet.SwitchProfile(S.Profiles.Keys.First(k => !string.Equals(k, old, StringComparison.OrdinalIgnoreCase)));
            S.Profiles.Remove(old);
            _fleet.SaveSoon();
            Rebuild();
        };
        p.Children.Add(Row("Active profile", pick));
        p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { newName, copy, rename, delete } });

        p.Children.Add(Header("Name label"));
        p.Children.Add(Row("Show character name", Check(t.ShowTextOverlay, v => t.ShowTextOverlay = v)));
        p.Children.Add(Row("Text color", ColorBox(t.TextColor, v => t.TextColor = v)));
        p.Children.Add(Row("Font and size", Pair(Text(t.TextFont, v => t.TextFont = v), Number(t.TextSize, 6, 72, v => t.TextSize = v))));
        p.Children.Add(Row("Margin (x, y)", Pair(Number(t.TextMarginX, 0, 500, v => t.TextMarginX = v), Number(t.TextMarginY, 0, 500, v => t.TextMarginY = v))));

        p.Children.Add(Header("Borders"));
        p.Children.Add(Row("Highlight the active client", Check(t.ShowActiveBorder, v => t.ShowActiveBorder = v)));
        p.Children.Add(Row("Active color and thickness", Pair(ColorBox(t.ActiveBorderColor, v => t.ActiveBorderColor = v), Number(t.ActiveBorderThickness, 0, 50, v => t.ActiveBorderThickness = v))));
        p.Children.Add(Row("Border on inactive clients", Check(t.ShowInactiveBorders, v => t.ShowInactiveBorders = v)));
        p.Children.Add(Row("Inactive color and thickness", Pair(ColorBox(t.InactiveBorderColor, v => t.InactiveBorderColor = v), Number(t.InactiveBorderThickness, 0, 50, v => t.InactiveBorderThickness = v))));

        p.Children.Add(Header("Thumbnails"));
        p.Children.Add(Row("Opacity (%)", Number(t.Opacity, 10, 100, v => t.Opacity = v)));
        p.Children.Add(Row("Always on top", Check(t.AlwaysOnTop, v => t.AlwaysOnTop = v)));
        p.Children.Add(Row("Hide when no EVE client has focus", Check(t.HideOnLostFocus, v => t.HideOnLostFocus = v)));
        p.Children.Add(Row("Cycle groups in screen order", Check(t.CycleInScreenOrder, v => t.CycleInScreenOrder = v)));
        p.Children.Add(Row("Arrange: per row, gap", Pair(Number(t.ArrangePerRow, 1, 20, v => t.ArrangePerRow = v), Number(t.ArrangeGap, 0, 60, v => t.ArrangeGap = v))));
        p.Children.Add(Row("Arrange: size (0 = first)", Pair(Number(t.ArrangeWidth, 0, 4000, v => t.ArrangeWidth = v), Number(t.ArrangeHeight, 0, 4000, v => t.ArrangeHeight = v))));
        var arrange = new Button { Content = "Arrange thumbnails now" };
        arrange.Click += (_, _) => _fleet.ArrangeThumbnails();
        p.Children.Add(arrange);
        p.Children.Add(Hint("Mouse: click = activate, Ctrl+click = minimize, right-drag = move (Ctrl = all), right+left drag = resize all (Ctrl = only this one)."));

        p.Children.Add(Header("Clients"));
        p.Children.Add(Row("Minimize inactive clients", Check(c.MinimizeInactiveClients, v => c.MinimizeInactiveClients = v)));
        p.Children.Add(Row("Always maximize", Check(c.AlwaysMaximize, v => c.AlwaysMaximize = v)));
        p.Children.Add(Row("Restore saved client positions", Check(c.TrackClientPositions, v => c.TrackClientPositions = v)));
        p.Children.Add(Row("Never minimize (one per line)", Lines(c.DontMinimizeClients, v => c.DontMinimizeClients = v)));
        return p;
    }

    void ProfileOp(string? name, Action<string> op)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name)) { Toast.Show("Enter a profile name first.", Toast.Kind.Warn); return; }
        if (S.Profiles.ContainsKey(name)) { Toast.Show($"Profile “{name}” already exists.", Toast.Kind.Warn); return; }
        op(name);
        _fleet.SaveSoon();
        Rebuild();
    }

    Control HotkeysTab()
    {
        var p = Panel();
        p.Children.Add(Hint("One hotkey per character. The character name must match the in-game name."));
        var rows = new StackPanel { Spacing = 6 };
        void Commit()
        {
            var map = new Dictionary<string, Hotkey>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows.Children.OfType<Grid>())
                if (r.Tag is (TextBox name, TextBox key) && !string.IsNullOrWhiteSpace(name.Text)
                    && AhkHotkeyParser.Parse(key.Text, out _) is { } hk)
                    map[name.Text.Trim()] = hk;
            P.Hotkeys = map;
            Changed();
        }
        void AddRow(string name, Hotkey? hk)
        {
            var n = new TextBox { Text = name, PlaceholderText = "Character name" };
            var k = new TextBox { Text = hk?.ToAhkString() ?? "", PlaceholderText = "Hotkey" };
            var del = new Button { Content = "✕" };
            var g = Columns(n, k, del);
            g.Tag = (n, k);
            n.LostFocus += (_, _) => Commit();
            k.LostFocus += (_, _) => { Validate(k); Commit(); };
            del.Click += (_, _) => { rows.Children.Remove(g); Commit(); };
            rows.Children.Add(g);
        }
        foreach (var (name, hk) in P.Hotkeys.OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase)) AddRow(name, hk);
        var add = new Button { Content = "Add hotkey" };
        add.Click += (_, _) => AddRow("", null);
        p.Children.Add(rows);
        p.Children.Add(add);
        return p;
    }

    Control GroupsTab()
    {
        var p = Panel();
        p.Children.Add(Hint("A hotkey group cycles through its characters with a forwards and a backwards hotkey."));
        foreach (var (name, group) in P.HotkeyGroups.OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var g = group;
            var gname = name;
            var remove = new Button { Content = "Delete group" };
            remove.Click += (_, _) => { P.HotkeyGroups.Remove(gname); Changed(); Rebuild(); };
            p.Children.Add(Header(gname));
            p.Children.Add(Row("Forwards / backwards", Pair(HotkeyBox(g.Forwards, h => g.Forwards = h), HotkeyBox(g.Backwards, h => g.Backwards = h))));
            p.Children.Add(Row("Characters (one per line)", Lines(g.Characters, v => g.Characters = v)));
            p.Children.Add(remove);
        }
        var newName = new TextBox { PlaceholderText = "Group name", Width = 200 };
        var add = new Button { Content = "Add group" };
        add.Click += (_, _) =>
        {
            var n = newName.Text?.Trim();
            if (string.IsNullOrEmpty(n) || P.HotkeyGroups.ContainsKey(n)) return;
            P.HotkeyGroups[n] = new HotkeyGroup();
            Changed();
            Rebuild();
        };
        p.Children.Add(Header("New group"));
        p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { newName, add } });
        return p;
    }

    Control ColorsTab()
    {
        var p = Panel();
        p.Children.Add(Row("Use custom colors per character", Check(P.CustomColorsActive, v => P.CustomColorsActive = v)));
        p.Children.Add(Hint("Empty fields use the profile colors. Colors as #RRGGBB."));
        var rows = new StackPanel { Spacing = 6 };
        rows.Children.Add(Columns(Label("Character"), Label("Text"), Label("Active border"), Label("Inactive border"), new Control()));
        void Commit()
        {
            var map = new Dictionary<string, CharacterColors>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rows.Children.OfType<Grid>())
                if (r.Tag is TextBox[] f && !string.IsNullOrWhiteSpace(f[0].Text))
                    map[f[0].Text!.Trim()] = new CharacterColors(NormColor(f[1].Text), NormColor(f[2].Text), NormColor(f[3].Text));
            P.CustomColors = map;
            Changed();
        }
        void AddRow(string name, CharacterColors? c)
        {
            var f = new[] { new TextBox { Text = name }, new TextBox { Text = c?.Text }, new TextBox { Text = c?.ActiveBorder }, new TextBox { Text = c?.InactiveBorder } };
            var del = new Button { Content = "✕" };
            var g = Columns(f[0], f[1], f[2], f[3], del);
            g.Tag = f;
            foreach (var box in f) box.LostFocus += (_, _) => Commit();
            del.Click += (_, _) => { rows.Children.Remove(g); Commit(); };
            rows.Children.Add(g);
        }
        foreach (var (name, c) in P.CustomColors.OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase)) AddRow(name, c);
        var add = new Button { Content = "Add character" };
        add.Click += (_, _) => AddRow("", null);
        p.Children.Add(rows);
        p.Children.Add(add);
        return p;
    }

    Control VisibilityTab()
    {
        var p = Panel();
        p.Children.Add(Hint("Checked characters get no thumbnail."));
        foreach (var name in _fleet.KnownCharacters().Union(P.HiddenThumbnails, StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase))
        {
            var n = name;
            p.Children.Add(Check(P.HiddenThumbnails.Contains(n), v => { if (v) P.HiddenThumbnails.Add(n); else P.HiddenThumbnails.Remove(n); }, n));
        }
        return p;
    }

    async Task ImportAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Pick EVE-X-Preview.json",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("EVE-X-Preview settings") { Patterns = ["EVE-X-Preview*.json", "*.json"] }],
        });
        if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
        try
        {
            var result = EveXPreviewImporter.ImportFile(path);
            SettingsStore.Default().Backup("before-import");
            _fleet.ReplaceSettings(result.Settings);
            _report = App.ImportReport(path, result);
            _tab = 0;
            Rebuild();
        }
        catch (Exception ex)
        {
            Log.Error("Import", ex);
            Toast.Show("Import failed: " + ex.Message, Toast.Kind.Warn, 8000);
        }
    }

    // --- field builders ---------------------------------------------------------------------------------------

    static StackPanel Panel() => new() { Spacing = 8 };
    static TextBlock Header(string text) => new() { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 12, 0, 0) };
    static TextBlock Hint(string text) => new() { Text = text, Opacity = 0.7, TextWrapping = TextWrapping.Wrap };
    static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.8 };

    static Grid Row(string label, Control field)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*") };
        var l = Label(label);
        Grid.SetColumn(field, 1);
        g.Children.Add(l);
        g.Children.Add(field);
        return g;
    }

    static Grid Columns(params Control[] cells)
    {
        // A trailing button (delete) or placeholder takes only its own width; the fields share the rest.
        var cols = cells.Select((c, i) => i == cells.Length - 1 && (c is Button || c.GetType() == typeof(Control)) ? "Auto" : "*");
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", cols)), ColumnSpacing = 6 };
        for (var i = 0; i < cells.Length; i++) { Grid.SetColumn(cells[i], i); g.Children.Add(cells[i]); }
        return g;
    }

    static Grid Pair(Control a, Control b) => Columns(a, b);

    CheckBox Check(bool value, Action<bool> set, string? content = null)
    {
        var c = new CheckBox { IsChecked = value, Content = content };
        c.IsCheckedChanged += (_, _) => { set(c.IsChecked == true); Changed(); };
        return c;
    }

    NumericUpDown Number(int value, int min, int max, Action<int> set)
    {
        var n = new NumericUpDown { Value = value, Minimum = min, Maximum = max, Increment = 1, FormatString = "0", MinWidth = 120 };
        n.ValueChanged += (_, _) => { if (n.Value is { } v) { set((int)v); Changed(); } };
        return n;
    }

    TextBox Text(string value, Action<string> set)
    {
        var t = new TextBox { Text = value };
        t.LostFocus += (_, _) => { set(t.Text ?? ""); Changed(); };
        return t;
    }

    TextBox ColorBox(string value, Action<string> set)
    {
        var t = new TextBox { Text = value, PlaceholderText = "#RRGGBB" };
        t.LostFocus += (_, _) =>
        {
            if (NormColor(t.Text) is { } c) { t.Text = c; set(c); Changed(); }
            else { Toast.Show($"“{t.Text}” is not a color. Use #RRGGBB.", Toast.Kind.Warn); t.Text = value; }
        };
        return t;
    }

    TextBox HotkeyBox(Hotkey? value, Action<Hotkey?> set)
    {
        var t = new TextBox { Text = value?.ToAhkString() ?? "", PlaceholderText = "none" };
        t.LostFocus += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(t.Text)) { set(null); Changed(); return; }
            if (Validate(t) is { } hk) { set(hk); Changed(); }
        };
        return t;
    }

    static Hotkey? Validate(TextBox t)
    {
        if (string.IsNullOrWhiteSpace(t.Text)) return null;
        var hk = AhkHotkeyParser.Parse(t.Text, out var error);
        if (hk is null) Toast.Show($"“{t.Text}” is not a valid hotkey ({error}).", Toast.Kind.Warn, 5000);
        else t.Text = hk.ToAhkString();
        return hk;
    }

    TextBox Lines(List<string> value, Action<List<string>> set)
    {
        var t = new TextBox { Text = string.Join(Environment.NewLine, value), AcceptsReturn = true, MinHeight = 90, TextWrapping = TextWrapping.NoWrap };
        t.LostFocus += (_, _) =>
        {
            set((t.Text ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList());
            Changed();
        };
        return t;
    }

    ComboBox Choice(IReadOnlyList<string> items, int selected, Action<int> set, bool apply = true)
    {
        var c = new ComboBox { ItemsSource = items, SelectedIndex = Math.Max(0, selected), MinWidth = 260 };
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) { set(c.SelectedIndex); if (apply) Changed(); } };
        return c;
    }

    static string? NormColor(string? c)
    {
        if (string.IsNullOrWhiteSpace(c)) return null;
        var hex = c.Trim().TrimStart('#');
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = hex[2..];
        return hex.Length == 6 && hex.All(Uri.IsHexDigit) ? "#" + hex.ToUpperInvariant() : null;
    }
}
