using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Fleetglass.Core;

namespace Fleetglass.App;

public sealed class App : Application
{
    FleetController? _fleet;
    Updater? _updater;
    TrayIcon? _tray;
    SettingsWindow? _settingsWindow;
    IClassicDesktopStyleApplicationLifetime? _desktop;
    string? _importReport;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
        Name = "Fleetglass";
    }

    public override void OnFrameworkInitializationCompleted()
    {
        _desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        var store = SettingsStore.Default();
        FleetglassSettings settings;
        try
        {
            var args = _desktop?.Args ?? [];
            var i = Array.IndexOf(args, "--import");
            settings = i >= 0 && i + 1 < args.Length ? Import(store, args[i + 1])
                : store.Exists ? store.Load() : FirstStart(store);
        }
        catch (Exception ex)
        {
            Log.Error("Loading settings", ex);
            store.Backup("unreadable");
            settings = new FleetglassSettings();
            Toast.Show("Your settings could not be read and were backed up. Fleetglass started with defaults.\n" + ex.Message, Toast.Kind.Warn, 10000);
        }

        _fleet = new FleetController(store, settings);
        _fleet.StateChanged += BuildTray;
        _updater = new Updater(_fleet);
        BuildTray();
        if (_desktop is not null) _desktop.ShutdownRequested += (_, _) => _fleet.Dispose();
        if (_importReport is not null) OpenSettings();
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>No settings yet: take over EVE-X-Preview's settings if we can find them.</summary>
    FleetglassSettings FirstStart(SettingsStore store)
    {
        // pre-release builds kept settings in %LOCALAPPDATA%\Fleetglass; the installer owns that folder now
        var old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fleetglass", "settings.json");
        if (File.Exists(old))
        {
            Directory.CreateDirectory(store.Directory);
            File.Copy(old, store.FilePath);
            return store.Load();
        }
        var path = FindEveXPreviewSettings();
        if (path is null)
        {
            _importReport = "No EVE-X-Preview settings were found automatically. Use “Import EVE-X-Preview settings…” to pick EVE-X-Preview.json.";
            return new FleetglassSettings();
        }
        var result = EveXPreviewImporter.ImportFile(path);
        store.Save(result.Settings);
        _importReport = ImportReport(path, result);
        Log.Info($"Imported {path} with {result.Warnings.Count} warnings");
        return result.Settings;
    }

    /// <summary>Command line: Fleetglass.exe --import "path\to\EVE-X-Preview.json" (replaces settings, backs up first).</summary>
    FleetglassSettings Import(SettingsStore store, string path)
    {
        var result = EveXPreviewImporter.ImportFile(path);
        store.Backup("before-import");
        store.Save(result.Settings);
        _importReport = ImportReport(path, result);
        return result.Settings;
    }

    public static string ImportReport(string path, EveXPreviewImporter.Result r) =>
        $"Imported settings from {path}: {r.Settings.Profiles.Count} profile(s)." +
        (r.Warnings.Count == 0 ? " Everything was taken over." : $"\n{r.Warnings.Count} item(s) skipped:\n• " + string.Join("\n• ", r.Warnings));

    /// <summary>EVE-X-Preview keeps EVE-X-Preview.json next to its exe; look next to a running copy.</summary>
    static string? FindEveXPreviewSettings()
    {
        foreach (var p in Process.GetProcessesByName("EVE-X-Preview"))
        {
            try
            {
                var dir = Path.GetDirectoryName(p.MainModule?.FileName);
                var json = dir is null ? null : Path.Combine(dir, "EVE-X-Preview.json");
                if (json is not null && File.Exists(json)) return json;
            }
            catch { /* access denied: other user / elevated */ }
        }
        return null;
    }

    void BuildTray()
    {
        if (_fleet is null) return;
        var menu = new NativeMenu();
        menu.Add(Item("Settings…", OpenSettings));

        var profiles = new NativeMenu();
        foreach (var name in _fleet.Settings.Profiles.Keys)
        {
            var n = name;
            profiles.Add(new NativeMenuItem(n)
            {
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = string.Equals(n, _fleet.Settings.Global.LastUsedProfile, StringComparison.OrdinalIgnoreCase),
                Command = new Cmd(() => _fleet.SwitchProfile(n)),
            });
        }
        menu.Add(new NativeMenuItem("Profile") { Menu = profiles });
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(new NativeMenuItem("Pause hotkeys") { ToggleType = MenuItemToggleType.CheckBox, IsChecked = _fleet.Suspended, Command = new Cmd(_fleet.ToggleSuspend) });
        menu.Add(Item("Arrange thumbnails", _fleet.ArrangeThumbnails));

        var positions = new NativeMenu();
        positions.Add(new NativeMenuItem("Restore client positions")
        {
            ToggleType = MenuItemToggleType.CheckBox,
            IsChecked = _fleet.Settings.ActiveProfile.Client.TrackClientPositions,
            Command = new Cmd(() =>
            {
                var c = _fleet.Settings.ActiveProfile.Client;
                c.TrackClientPositions = !c.TrackClientPositions;
                _fleet.SaveSoon();
                BuildTray();
            }),
        });
        positions.Add(Item("Save client positions now", () => { _fleet.SaveClientPositions(); Toast.Show("Client positions saved.", Toast.Kind.Ok); }));
        positions.Add(new NativeMenuItemSeparator());
        positions.Add(Item("Save thumbnail positions now", () => { _fleet.SaveThumbnailPositions(); Toast.Show("Thumbnail positions saved.", Toast.Kind.Ok); }));
        menu.Add(new NativeMenuItem("Positions") { Menu = positions });
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(Item("Close all EVE clients…", ConfirmCloseAll));
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(Item("Check for updates", () => _ = _updater?.CheckAsync(manual: true)));
        menu.Add(Item("Exit", () => _desktop?.Shutdown()));

        if (_tray is null)
        {
            using var icon = AssetLoader.Open(new Uri("avares://Fleetglass/Assets/fleetglass.ico"));
            _tray = new TrayIcon { Icon = new WindowIcon(icon) };
            _tray.Clicked += (_, _) => OpenSettings();
            TrayIcon.SetIcons(this, [_tray]);
        }
        _tray.Menu = menu;
        _tray.ToolTipText = $"Fleetglass {Updater.CurrentVersion}\nProfile: {_fleet.Settings.Global.LastUsedProfile}{(_fleet.Suspended ? "\nHotkeys paused" : "")}";
    }

    static NativeMenuItem Item(string header, Action action) => new(header) { Command = new Cmd(action) };

    void ConfirmCloseAll()
    {
        var n = _fleet?.ClientCount ?? 0;
        if (n == 0) { Toast.Show("No EVE clients are running."); return; }
        var dialog = new ConfirmWindow($"Close {n} EVE client{(n == 1 ? "" : "s")}?\n\nEach client gets a normal close request, like clicking its X.", $"Close {n}");
        dialog.Confirmed += () => _fleet?.CloseAllClients();
        dialog.Show();
    }

    void OpenSettings()
    {
        if (_fleet is null) return;
        if (_settingsWindow is { } open) { open.Activate(); return; }
        _settingsWindow = new SettingsWindow(_fleet, _importReport, () => _ = _updater?.CheckAsync(manual: true));
        _importReport = null;
        _settingsWindow.Closed += (_, _) => { _settingsWindow = null; _fleet.SettingsWindowHandle = 0; BuildTray(); };
        _settingsWindow.Opened += (_, _) => _fleet.SettingsWindowHandle = _settingsWindow?.TryGetPlatformHandle()?.Handle ?? 0;
        _settingsWindow.Show();
    }

    sealed class Cmd(Action action) : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter)
        {
            try { action(); }
            catch (Exception ex) { Log.Error("Tray command", ex); Toast.Show(ex.Message, Toast.Kind.Warn, 6000); }
        }
    }
}
