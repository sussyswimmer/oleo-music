using System.Windows;
using Forms = System.Windows.Forms;

namespace Cadence;

/// <summary>What the tray menu can ask the app to do.</summary>
public sealed record TrayActions(
    Action PlayPause,
    Action Next,
    Action Previous,
    Action ShowArt,
    Action ShowSettings,
    Action ShowDetails,
    Action Quit);

/// <summary>The notification-area icon and its menu: Cadence's only permanent UI.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly AppSettings settings;
    private readonly NowPlayingStore store;
    private readonly Forms.NotifyIcon icon;
    private readonly Forms.ContextMenuStrip menu;
    private readonly Forms.ToolStripMenuItem nowPlayingItem;
    private readonly Forms.ToolStripMenuItem playPauseItem;
    private readonly Forms.ToolStripMenuItem nextItem;
    private readonly Forms.ToolStripMenuItem previousItem;
    private readonly Forms.ToolStripMenuItem playerBarItem;
    private readonly Forms.ToolStripMenuItem launchAtLoginItem;
    private readonly Forms.ToolStripMenuItem allowStartupItem;

    public TrayIcon(AppSettings settings, NowPlayingStore store, TrayActions actions)
    {
        this.settings = settings;
        this.store = store;

        nowPlayingItem = new Forms.ToolStripMenuItem { Enabled = false };
        playPauseItem = new Forms.ToolStripMenuItem("Play", null, (_, _) => actions.PlayPause());
        nextItem = new Forms.ToolStripMenuItem("Next", null, (_, _) => actions.Next());
        previousItem = new Forms.ToolStripMenuItem("Previous", null, (_, _) => actions.Previous());
        playerBarItem = new Forms.ToolStripMenuItem("Show player bar", null, (_, _) => settings.PlayerBarEnabled = !settings.PlayerBarEnabled);
        launchAtLoginItem = new Forms.ToolStripMenuItem("Launch at login", null, (_, _) => settings.LaunchAtLogin = !settings.LaunchAtLogin);
        allowStartupItem = new Forms.ToolStripMenuItem("Allow in Startup apps…", null, (_, _) => SystemSettings.OpenStartupApps());

        var troubleshooting = new Forms.ToolStripMenuItem("Troubleshooting");
        troubleshooting.DropDownItems.AddRange(new Forms.ToolStripItem[]
        {
            new Forms.ToolStripMenuItem("Now playing details…", null, (_, _) => actions.ShowDetails()),
            new Forms.ToolStripMenuItem("Open log folder", null, (_, _) => SystemSettings.OpenFolder(Log.Folder)),
        });

        menu = new Forms.ContextMenuStrip();
        menu.Items.AddRange(new Forms.ToolStripItem[]
        {
            nowPlayingItem,
            playPauseItem,
            nextItem,
            previousItem,
            new Forms.ToolStripSeparator(),
            playerBarItem,
            new Forms.ToolStripMenuItem("Full-screen album art", null, (_, _) => actions.ShowArt()),
            new Forms.ToolStripSeparator(),
            launchAtLoginItem,
            allowStartupItem,
            new Forms.ToolStripMenuItem("Settings…", null, (_, _) => actions.ShowSettings()),
            new Forms.ToolStripSeparator(),
            troubleshooting,
            new Forms.ToolStripMenuItem("Quit Cadence", null, (_, _) => actions.Quit()),
        });
        menu.Opening += (_, _) => Refresh();

        icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Cadence",
            ContextMenuStrip = menu,
            Visible = true,
        };
        store.Changed += (_, _) => UpdateTooltip();
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
    }

    private void Refresh()
    {
        var track = store.Track;
        nowPlayingItem.Text = store.MediaControlsUnavailable
            ? "Windows media controls aren't available"
            : track is null
                ? "Spotify isn't playing"
                : MenuText($"{track.Title} — {track.Artist}");
        playPauseItem.Text = store.State == PlaybackState.Playing ? "Pause" : "Play";
        playPauseItem.Enabled = store.Controls.CanPlayPause;
        nextItem.Enabled = store.Controls.CanNext;
        previousItem.Enabled = store.Controls.CanPrevious;

        playerBarItem.Checked = settings.PlayerBarEnabled;
        settings.RefreshLaunchAtLogin();
        launchAtLoginItem.Checked = settings.LaunchAtLogin;
        allowStartupItem.Visible = settings.LaunchAtLoginBlocked;
    }

    private void UpdateTooltip()
    {
        var text = store.Track is { } track ? $"{track.Title} — {track.Artist}" : "Cadence";
        // Windows caps notification-area tooltips at 127 characters.
        icon.Text = Formatting.Truncate(text, 127);
    }

    /// <summary>Menu items treat "&amp;" as a shortcut-key marker; double it to show it.</summary>
    private static string MenuText(string text) => Formatting.Truncate(text, 60).Replace("&", "&&", StringComparison.Ordinal);

    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Cadence.ico"));
            using var stream = resource!.Stream;
            return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }
        catch (Exception exception)
        {
            // A missing tray icon would leave Cadence with no visible UI at all.
            Log.Error("Couldn't load the tray icon; using the app's own", exception);
            return (Environment.ProcessPath is { } path ? System.Drawing.Icon.ExtractAssociatedIcon(path) : null)
                ?? System.Drawing.SystemIcons.Application;
        }
    }
}
