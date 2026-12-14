using System.Diagnostics;
using System.Reflection;
using Avalonia.Threading;
using Fleetglass.Core;
using Velopack;
using Velopack.Sources;

namespace Fleetglass.App;

/// <summary>Update checks against GitHub Releases via Velopack: on start (after 30 s), every 24 h, and on request.</summary>
public sealed class Updater
{
    public const string RepoUrl = "https://github.com/mbroekman/fleetglass";
    readonly FleetController _fleet;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    bool _busy;

    public Updater(FleetController fleet)
    {
        _fleet = fleet;
        _timer.Tick += async (_, _) =>
        {
            _timer.Interval = TimeSpan.FromHours(24);
            if (_fleet.Settings.Global.Updates.CheckAutomatically) await CheckAsync(manual: false);
        };
        _timer.Start();
    }

    UpdateManager Manager() =>
        new(new GithubSource(RepoUrl, null, _fleet.Settings.Global.Updates.IncludePrereleases));

    public static string CurrentVersion
    {
        get
        {
            try { if (new UpdateManager(RepoUrl).CurrentVersion is { } v) return v.ToString(); } catch { }
            var info = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            return (info?.Split('+')[0] ?? "dev") + " (not installed)";
        }
    }

    public async Task CheckAsync(bool manual)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var mgr = Manager();
            if (!mgr.IsInstalled)
            {
                if (manual) Toast.Show("Updates work in the installed Fleetglass, not in a development build.");
                return;
            }
            var update = await mgr.CheckForUpdatesAsync();
            if (update is null)
            {
                if (manual) Toast.Show($"Fleetglass {mgr.CurrentVersion} is up to date.", Toast.Kind.Ok);
                return;
            }
            var version = update.TargetFullRelease.Version.ToString();
            if (!manual && version == _fleet.Settings.Global.Updates.SkippedVersion) return;
            var prompt = new UpdateWindow(version);
            prompt.Install += async () => await InstallAsync(mgr, update);
            prompt.ReleaseNotes += () => Process.Start(new ProcessStartInfo($"{RepoUrl}/releases/tag/v{version}") { UseShellExecute = true });
            prompt.Skip += () => { _fleet.Settings.Global.Updates.SkippedVersion = version; _fleet.SaveSoon(); };
            prompt.Show();
        }
        catch (Exception ex)
        {
            Log.Error("Update check", ex);
            if (manual) Toast.Show("Could not check for updates: " + ex.Message, Toast.Kind.Warn, 6000);
        }
        finally { _busy = false; }
    }

    async Task InstallAsync(UpdateManager mgr, UpdateInfo update)
    {
        try
        {
            Toast.Show($"Downloading Fleetglass {update.TargetFullRelease.Version}…", Toast.Kind.Info, 60000);
            await mgr.DownloadUpdatesAsync(update);
            SettingsStore.Default().Backup($"before-update-{update.TargetFullRelease.Version}");
            _fleet.Dispose(); // saves positions and settings, removes hooks
            mgr.ApplyUpdatesAndRestart(update);
        }
        catch (Exception ex)
        {
            Log.Error("Update install", ex);
            Toast.Show("The update failed: " + ex.Message, Toast.Kind.Warn, 8000);
        }
    }
}
