using System.Reflection;
using System.Windows;

namespace Cadence;

/// <summary>
/// A tray app: no main window and no taskbar button. Lives until "Quit Cadence".
/// </summary>
public partial class App : Application
{
    private Mutex? singleInstance;
    private AppSettings? settings;
    private TrayIcon? tray;

    public static string Version { get; } =
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        singleInstance = new Mutex(initiallyOwned: true, @"Local\Cadence.SingleInstance", out bool isFirstCopy);
        if (!isFirstCopy)
        {
            Log.Info("Cadence is already running; this copy exits.");
            singleInstance.Dispose();
            singleInstance = null;
            Shutdown();
            return;
        }

        LogUnhandledErrors();
        Log.Info($"Cadence {Version} starting on {Environment.OSVersion.VersionString}");

        settings = AppSettings.Load();
        LaunchAtLogin.RefreshPath();
        tray = new TrayIcon(settings, quit: Shutdown);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        tray?.Dispose();
        settings?.SaveNow();
        if (singleInstance is not null)
        {
            singleInstance.ReleaseMutex();
            singleInstance.Dispose();
            Log.Info("Cadence quit");
        }
        base.OnExit(e);
    }

    private void LogUnhandledErrors()
    {
        // A tray app that disappears is worse than one that logs and carries on.
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Unhandled error", args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled error (fatal)", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unobserved task error", args.Exception);
            args.SetObserved();
        };
    }
}
