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
    private NowPlayingStore? store;
    private MediaSessionService? media;
    private FullScreenAppWatcher? fullScreenApps;
    private SessionState? session;
    private TopBarWindow? topBar;
    private TrayIcon? tray;
    private DiagnosticsWindow? diagnostics;
    private FullScreenArtWindow? art;
    private SettingsWindow? settingsWindow;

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
        store = new NowPlayingStore();
        media = new MediaSessionService(store, Dispatcher);
        var spotify = media;
        tray = new TrayIcon(settings, store, new TrayActions(
            PlayPause: () => _ = spotify.PlayPauseAsync(),
            Next: () => _ = spotify.NextAsync(),
            Previous: () => _ = spotify.PreviousAsync(),
            ShowArt: ShowArt,
            ShowSettings: ShowSettings,
            ShowDetails: ShowDiagnostics,
            Quit: Shutdown));
        fullScreenApps = new FullScreenAppWatcher();
        session = new SessionState();
        topBar = new TopBarWindow(store, settings, media, fullScreenApps, session, openArt: ShowArt);
        _ = media.StartAsync();
    }

    private void ShowArt()
    {
        if (art is null)
        {
            art = new FullScreenArtWindow(store!, settings!, media!, session!);
            // The bar would sit on top of the art; hide it while the art is in front.
            art.Activated += (_, _) => topBar?.SetSuppressed(true);
            art.Deactivated += (_, _) => topBar?.SetSuppressed(false);
            art.Closed += (_, _) =>
            {
                topBar?.SetSuppressed(false);
                art = null;
            };
            art.Show();
        }
        if (art.WindowState == WindowState.Minimized)
        {
            art.WindowState = WindowState.Maximized;
        }
        art.Activate();
    }

    private void ShowSettings()
    {
        if (settingsWindow is null)
        {
            settingsWindow = new SettingsWindow(settings!, store!);
            settingsWindow.Closed += (_, _) => settingsWindow = null;
            settingsWindow.Show();
        }
        settingsWindow.Activate();
    }

    private void ShowDiagnostics()
    {
        if (diagnostics is null)
        {
            diagnostics = new DiagnosticsWindow(store!);
            diagnostics.Closed += (_, _) => diagnostics = null;
            diagnostics.Show();
        }
        diagnostics.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Every window has already been closed by the time Exit runs.
        tray?.Dispose();
        fullScreenApps?.Dispose();
        session?.Dispose();
        media?.Dispose();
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
        // Tray menu clicks run inside Windows Forms, which reports errors separately; with no
        // handler here it would show its own crash dialog instead.
        System.Windows.Forms.Application.ThreadException += (_, args) => Log.Error("Unhandled error in the tray menu", args.Exception);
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
