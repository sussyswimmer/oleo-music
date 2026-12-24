using System.Windows;

namespace Cadence;

public partial class SettingsWindow : Window
{
    private readonly AppSettings settings;
    private readonly NowPlayingStore store;

    public SettingsWindow(AppSettings settings, NowPlayingStore store)
    {
        InitializeComponent();
        this.settings = settings;
        this.store = store;
        DataContext = settings;
        VersionText.Text = $"Cadence {App.Version}";
        UpdateHoverDelayLabel();
        UpdateMediaControlsNotice();

        store.Changed += OnStoreChanged;
        Closed += (_, _) => store.Changed -= OnStoreChanged;
        // Startup apps can be changed in Windows Settings while this window is open.
        Activated += (_, _) => settings.RefreshLaunchAtLogin();
    }

    private void OnStoreChanged(object? sender, EventArgs e) => UpdateMediaControlsNotice();

    private void UpdateMediaControlsNotice() =>
        MediaControlsNotice.Visibility = store.MediaControlsUnavailable ? Visibility.Visible : Visibility.Collapsed;

    private void OnHoverDelayChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateHoverDelayLabel();

    private void UpdateHoverDelayLabel()
    {
        // Can run while the window is still being built.
        if (HoverDelayLabel is not null)
        {
            HoverDelayLabel.Text = $"{Math.Round(settings.HoverDelaySeconds * 1000)} ms";
        }
    }

    private void OnOpenStartupApps(object sender, RoutedEventArgs e) => SystemSettings.OpenStartupApps();
}
