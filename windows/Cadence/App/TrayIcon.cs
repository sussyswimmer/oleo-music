using System.Windows;
using Forms = System.Windows.Forms;

namespace Cadence;

/// <summary>The notification-area icon and its menu: Cadence's only permanent UI.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly AppSettings settings;
    private readonly Forms.NotifyIcon icon;
    private readonly Forms.ContextMenuStrip menu;
    private readonly Forms.ToolStripMenuItem launchAtLoginItem;
    private readonly Forms.ToolStripMenuItem allowStartupItem;

    public TrayIcon(AppSettings settings, Action quit)
    {
        this.settings = settings;

        launchAtLoginItem = new Forms.ToolStripMenuItem("Launch at login", null, (_, _) => settings.LaunchAtLogin = !settings.LaunchAtLogin);
        allowStartupItem = new Forms.ToolStripMenuItem("Allow in Startup apps…", null, (_, _) => SystemSettings.OpenStartupApps());

        menu = new Forms.ContextMenuStrip();
        menu.Items.AddRange(new Forms.ToolStripItem[]
        {
            new Forms.ToolStripMenuItem($"Cadence {App.Version}") { Enabled = false },
            new Forms.ToolStripSeparator(),
            launchAtLoginItem,
            allowStartupItem,
            new Forms.ToolStripSeparator(),
            new Forms.ToolStripMenuItem("Open log folder", null, (_, _) => SystemSettings.OpenFolder(Log.Folder)),
            new Forms.ToolStripSeparator(),
            new Forms.ToolStripMenuItem("Quit Cadence", null, (_, _) => quit()),
        });
        menu.Opening += (_, _) => Refresh();

        icon = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Cadence",
            ContextMenuStrip = menu,
            Visible = true,
        };
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
    }

    private void Refresh()
    {
        settings.RefreshLaunchAtLogin();
        launchAtLoginItem.Checked = settings.LaunchAtLogin;
        allowStartupItem.Visible = settings.LaunchAtLoginBlocked;
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Cadence.ico"));
        using var stream = resource!.Stream;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }
}
