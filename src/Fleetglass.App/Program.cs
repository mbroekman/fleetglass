using Avalonia;

namespace Fleetglass.App;

static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Must run first: handles the installer/updater hooks and exits when Velopack calls us for those.
        Velopack.VelopackApp.Build().Run();
        using var single = new Mutex(true, @"Local\Fleetglass.SingleInstance", out var first);
        if (!first) return;

        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("Unhandled", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Log.Error("Unobserved task", e.Exception); e.SetObserved(); };
        try
        {
            AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
        }
        catch (Exception ex)
        {
            Log.Error("Fatal", ex);
            throw;
        }
    }
}
