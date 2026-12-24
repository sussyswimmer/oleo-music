using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Cadence;

/// <summary>Raw now-playing values from Windows, for checking the Spotify connection.</summary>
public partial class DiagnosticsWindow : Window
{
    private readonly NowPlayingStore store;
    private readonly DispatcherTimer liveTimer;

    public DiagnosticsWindow(NowPlayingStore store)
    {
        InitializeComponent();
        this.store = store;
        // Only while open, for the live position.
        liveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.5) };
        liveTimer.Tick += (_, _) => Render();
        store.Changed += OnStoreChanged;
        Loaded += (_, _) => liveTimer.Start();
        Closed += (_, _) =>
        {
            liveTimer.Stop();
            store.Changed -= OnStoreChanged;
        };
        Render();
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Render();

    private void Render()
    {
        var now = DateTimeOffset.Now;
        var d = store.Diagnostics;
        var track = store.Track;
        var report = new StringBuilder()
            .AppendLine($"Cadence {App.Version} on {Environment.OSVersion.VersionString}")
            .AppendLine($"Read at:         {(d.ReadAt == DateTimeOffset.MinValue ? "—" : d.ReadAt.ToString("HH:mm:ss.fff"))}")
            .AppendLine($"Media sessions:  {d.Sessions}")
            .AppendLine($"Following:       {d.FollowedApp ?? "—"}")
            .AppendLine($"Status:          {d.Status}{(store.MediaControlsUnavailable ? " (Windows media controls unavailable)" : "")}")
            .AppendLine($"Title:           {track?.Title ?? "—"}")
            .AppendLine($"Artist:          {track?.Artist ?? "—"}")
            .AppendLine($"Album:           {track?.Album ?? "—"}")
            .AppendLine($"Position:        {Formatting.PlaybackTime(store.CurrentPosition(now))} of {Formatting.PlaybackTime(store.DurationSeconds)}")
            .AppendLine($"Anchor:          {Formatting.PlaybackTime(store.Position.Seconds)} at {store.Position.At.ToLocalTime():HH:mm:ss.fff}")
            .AppendLine($"Paused since:    {store.PausedSince?.ToLocalTime().ToString("HH:mm:ss") ?? "—"}")
            .AppendLine($"Controls:        {d.Controls}")
            .AppendLine($"Timeline:        {d.Timeline}")
            .AppendLine($"Artwork:         {d.Artwork}");
        var text = report.ToString();
        if (Report.Text != text)
        {
            Report.Text = text;
        }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(Report.Text);
            CopyButton.Content = "Copied";
        }
        catch (System.Runtime.InteropServices.COMException exception)
        {
            // Another app can hold the clipboard open for a moment.
            Log.Warn($"Couldn't copy: {exception.Message}");
            CopyButton.Content = "Try again";
        }
    }

    private void OnOpenLogFolder(object sender, RoutedEventArgs e) => SystemSettings.OpenFolder(Log.Folder);
}
