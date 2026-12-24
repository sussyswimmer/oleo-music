using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Cadence;

/// <summary>
/// The player bar at the top centre of the main display, the Windows stand-in for the notch:
/// a small pill with the artwork (and title) that opens into a player on hover.
/// </summary>
public partial class TopBarWindow : Window
{
    private static readonly Duration ExpandDuration = new(TimeSpan.FromMilliseconds(260));
    private static readonly Duration CollapseDuration = new(TimeSpan.FromMilliseconds(200));
    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(120));
    private static readonly TimeSpan CollapseDelay = TimeSpan.FromMilliseconds(250);
    private static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };

    private readonly NowPlayingStore store;
    private readonly AppSettings settings;
    private readonly MediaSessionService media;
    private readonly FullScreenAppWatcher fullScreenApps;
    private readonly SessionState session;
    private readonly Action? openArt;
    private readonly DispatcherTimer hoverTimer = new();
    private readonly DispatcherTimer collapseTimer = new() { Interval = CollapseDelay };
    // Only runs while the expanded player is on screen and playing.
    private readonly DispatcherTimer progressTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };

    private bool expanded;
    private bool suppressed;
    private bool chipDimmed;
    private bool artPressed;
    private bool closed;
    private double? scrubFraction;
    private string? shownTrackKey;
    private BitmapSource? shownArtwork;
    private double collapsedWidth = TopBarLayout.CollapsedWidth(0, false);

    public TopBarWindow(
        NowPlayingStore store,
        AppSettings settings,
        MediaSessionService media,
        FullScreenAppWatcher fullScreenApps,
        SessionState session,
        Action? openArt)
    {
        InitializeComponent();
        this.store = store;
        this.settings = settings;
        this.media = media;
        this.fullScreenApps = fullScreenApps;
        this.session = session;
        this.openArt = openArt;

        Width = TopBarLayout.WindowWidth;
        Height = TopBarLayout.WindowHeight;
        ExpandedContent.Width = TopBarLayout.ExpandedWidth;
        ExpandedContent.Height = TopBarLayout.ExpandedHeight;
        CollapsedTitle.MaxWidth = TopBarLayout.MaxCollapsedTitleWidth;
        if (openArt is null)
        {
            FullScreenButton.Visibility = Visibility.Collapsed;
            ArtButton.Cursor = null;
            ArtButton.ToolTip = null;
        }
        SetPillSize(collapsedWidth, TopBarLayout.CollapsedHeight, animated: false);

        hoverTimer.Tick += (_, _) =>
        {
            hoverTimer.Stop();
            Expand();
        };
        collapseTimer.Tick += (_, _) =>
        {
            collapseTimer.Stop();
            Collapse(animated: true);
        };
        progressTimer.Tick += (_, _) => RenderProgress();

        store.Changed += OnStoreChanged;
        settings.PropertyChanged += OnSettingChanged;
        fullScreenApps.Changed += OnConditionsChanged;
        session.Changed += OnConditionsChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        DpiChanged += (_, _) => Reposition();
        Closed += (_, _) =>
        {
            closed = true;
            hoverTimer.Stop();
            collapseTimer.Stop();
            progressTimer.Stop();
            store.Changed -= OnStoreChanged;
            settings.PropertyChanged -= OnSettingChanged;
            fullScreenApps.Changed -= OnConditionsChanged;
            session.Changed -= OnConditionsChanged;
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        };

        // Create the window now, so it's a no-focus tool window before it's ever shown.
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        NativeMethods.MakeToolWindowThatNeverActivates(hwnd);
        Reposition();
        Render();
    }

    /// <summary>Hides the bar while something else covers the screen (the full-screen album art).</summary>
    public void SetSuppressed(bool value)
    {
        suppressed = value;
        UpdateVisibility();
    }

    private bool ShouldShow =>
        settings.PlayerBarEnabled
        && !suppressed
        && store.Track is not null
        && store.State != PlaybackState.Idle
        && !(settings.HideOverFullScreenApps && fullScreenApps.IsFullScreenAppActive);

    private void OnStoreChanged(object? sender, EventArgs e) => Render();

    private void OnConditionsChanged(object? sender, EventArgs e)
    {
        UpdateVisibility();
        UpdateProgressTimer();
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.PlayerBarEnabled):
            case nameof(AppSettings.HideOverFullScreenApps):
                UpdateVisibility();
                break;
            case nameof(AppSettings.ShowTitleWhenCollapsed):
            case nameof(AppSettings.DimArtworkWhenPaused):
                Render();
                break;
        }
    }

    private void OnSystemParameterChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea))
        {
            Reposition();
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => Reposition();

    /// <summary>Top centre of the main display's work area, so it sits below a top taskbar.</summary>
    private void Reposition()
    {
        var screen = Forms.Screen.PrimaryScreen;
        if (screen is null)
        {
            return;
        }
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var area = screen.WorkingArea;
        var (left, top) = TopBarLayout.WindowPosition(area.Left / scale, area.Top / scale, area.Width / scale);
        Left = left;
        Top = top;
    }

    private void Render()
    {
        var track = store.Track;
        if (track?.Key != shownTrackKey)
        {
            shownTrackKey = track?.Key;
            FadeIn(TitleText);
            FadeIn(ArtistText);
        }
        TitleText.Text = track?.Title ?? "";
        ArtistText.Text = track?.Artist ?? "";
        TitleText.ToolTip = track is null ? null : $"{track.Title}\n{track.Artist}\n{track.Album}".TrimEnd();

        if (!ReferenceEquals(store.Artwork, shownArtwork))
        {
            shownArtwork = store.Artwork;
            var brush = shownArtwork is null ? null : new ImageBrush(shownArtwork) { Stretch = Stretch.UniformToFill };
            brush?.Freeze();
            Art.Background = brush;
            Chip.Background = brush is null ? new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3A)) : brush;
        }

        var playing = store.State == PlaybackState.Playing;
        PlayPauseButton.Content = playing ? "\uE769" : "\uE768";
        PlayPauseButton.ToolTip = playing ? "Pause" : "Play";
        PlayPauseButton.IsEnabled = store.Controls.CanPlayPause;
        PreviousButton.IsEnabled = store.Controls.CanPrevious;
        NextButton.IsEnabled = store.Controls.CanNext;
        Scrubber.Cursor = CanSeek ? Cursors.Hand : null;

        DimChip(settings.DimArtworkWhenPaused && store.State == PlaybackState.Paused);
        UpdateCollapsedWidth(track);
        RenderProgress();
        UpdateVisibility();
        UpdateProgressTimer();
    }

    private bool CanSeek => store.Controls.CanSeek && store.DurationSeconds > 0;

    private void UpdateCollapsedWidth(Track? track)
    {
        var showTitle = settings.ShowTitleWhenCollapsed && track is not null;
        CollapsedTitle.Text = track?.Title ?? "";
        CollapsedTitle.Visibility = showTitle ? Visibility.Visible : Visibility.Collapsed;
        double titleWidth = 0;
        if (showTitle)
        {
            CollapsedTitle.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            // DesiredSize includes the margin, and the layout adds its own gap.
            titleWidth = CollapsedTitle.DesiredSize.Width - CollapsedTitle.Margin.Left - CollapsedTitle.Margin.Right;
        }
        var width = TopBarLayout.CollapsedWidth(titleWidth, showTitle);
        if (width != collapsedWidth)
        {
            collapsedWidth = width;
            if (!expanded)
            {
                SetPillSize(width, TopBarLayout.CollapsedHeight, animated: IsVisible);
            }
        }
    }

    /// <summary>Paused artwork fades back after a couple of seconds, so a quick pause doesn't flicker.</summary>
    private void DimChip(bool dim)
    {
        if (dim == chipDimmed)
        {
            return;
        }
        chipDimmed = dim;
        Chip.BeginAnimation(OpacityProperty, new DoubleAnimation(dim ? 0.4 : 1, new Duration(TimeSpan.FromMilliseconds(400)))
        {
            BeginTime = dim ? TimeSpan.FromSeconds(2) : TimeSpan.Zero,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
        });
    }

    private void UpdateVisibility()
    {
        // Other windows closing during shutdown can still ask; a closed window can't be shown.
        if (closed)
        {
            return;
        }
        var show = ShouldShow;
        if (show && !IsVisible)
        {
            Reposition();
            Show();
        }
        else if (!show && IsVisible)
        {
            hoverTimer.Stop();
            collapseTimer.Stop();
            CancelScrub();
            Collapse(animated: false);
            Hide();
        }
    }

    private void UpdateProgressTimer()
    {
        var run = expanded && IsVisible && session.IsScreenInUse && store.State == PlaybackState.Playing;
        if (run && !progressTimer.IsEnabled)
        {
            RenderProgress();
            progressTimer.Start();
        }
        else if (!run && progressTimer.IsEnabled)
        {
            progressTimer.Stop();
        }
    }

    private void RenderProgress()
    {
        var duration = store.DurationSeconds;
        var position = scrubFraction is { } fraction ? fraction * duration : store.CurrentPosition(DateTimeOffset.Now);
        var shown = duration > 0 ? Math.Clamp(position / duration, 0, 1) : 0;
        ProgressFill.Width = Math.Round(TopBarLayout.ProgressWidth * shown, 1);
        ElapsedText.Text = Formatting.PlaybackTime(position);
        DurationText.Text = duration > 0 ? Formatting.PlaybackTime(duration) : "";
    }

    // Hover: open after the hover delay, close a moment after the pointer leaves.

    private void OnPillMouseEnter(object sender, MouseEventArgs e)
    {
        collapseTimer.Stop();
        if (expanded)
        {
            return;
        }
        var delay = settings.HoverDelaySeconds;
        if (delay <= 0)
        {
            Expand();
            return;
        }
        hoverTimer.Interval = TimeSpan.FromSeconds(delay);
        hoverTimer.Start();
    }

    private void OnPillMouseLeave(object sender, MouseEventArgs e)
    {
        hoverTimer.Stop();
        if (expanded && scrubFraction is null)
        {
            collapseTimer.Start();
        }
    }

    /// <summary>A click (or tap) on the collapsed pill opens it right away.</summary>
    private void OnPillMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!expanded)
        {
            hoverTimer.Stop();
            Expand();
            e.Handled = true;
        }
    }

    private void Expand()
    {
        if (expanded || !IsVisible)
        {
            return;
        }
        expanded = true;
        SetPillSize(TopBarLayout.ExpandedWidth, TopBarLayout.ExpandedHeight, animated: true);
        Fade(CollapsedContent, 0, TimeSpan.Zero);
        ExpandedContent.Visibility = Visibility.Visible;
        ExpandedContent.IsHitTestVisible = true;
        Fade(ExpandedContent, 1, TimeSpan.FromMilliseconds(80));
        Shadow.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(0.4, ExpandDuration));
        UpdateProgressTimer();
    }

    private void Collapse(bool animated)
    {
        if (!expanded)
        {
            return;
        }
        expanded = false;
        artPressed = false;
        SetPillSize(collapsedWidth, TopBarLayout.CollapsedHeight, animated);
        ExpandedContent.IsHitTestVisible = false;
        if (animated)
        {
            var fadeOut = new DoubleAnimation(0, FadeDuration);
            fadeOut.Completed += (_, _) =>
            {
                if (!expanded)
                {
                    ExpandedContent.Visibility = Visibility.Collapsed;
                }
            };
            ExpandedContent.BeginAnimation(OpacityProperty, fadeOut);
            Fade(CollapsedContent, 1, TimeSpan.FromMilliseconds(100));
            Shadow.BeginAnimation(DropShadowEffect.OpacityProperty, new DoubleAnimation(0, CollapseDuration));
        }
        else
        {
            ExpandedContent.BeginAnimation(OpacityProperty, null);
            ExpandedContent.Opacity = 0;
            ExpandedContent.Visibility = Visibility.Collapsed;
            CollapsedContent.BeginAnimation(OpacityProperty, null);
            CollapsedContent.Opacity = 1;
            Shadow.BeginAnimation(DropShadowEffect.OpacityProperty, null);
            Shadow.Opacity = 0;
        }
        UpdateProgressTimer();
    }

    private void SetPillSize(double width, double height, bool animated)
    {
        foreach (var element in new FrameworkElement[] { Pill, PillShadow })
        {
            if (animated)
            {
                var duration = expanded ? ExpandDuration : CollapseDuration;
                element.BeginAnimation(WidthProperty, new DoubleAnimation(width, duration) { EasingFunction = Ease });
                element.BeginAnimation(HeightProperty, new DoubleAnimation(height, duration) { EasingFunction = Ease });
            }
            else
            {
                element.BeginAnimation(WidthProperty, null);
                element.BeginAnimation(HeightProperty, null);
                element.Width = width;
                element.Height = height;
            }
        }
    }

    private static void Fade(UIElement element, double to, TimeSpan delay) =>
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(to, FadeDuration) { BeginTime = delay });

    private static void FadeIn(UIElement element) =>
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(250))));

    // Scrubbing: drag along the progress bar, seek on release.

    private void OnScrubDown(object sender, MouseButtonEventArgs e)
    {
        if (!CanSeek)
        {
            return;
        }
        scrubFraction = FractionAt(e);
        Scrubber.CaptureMouse();
        collapseTimer.Stop();
        RenderProgress();
        e.Handled = true;
    }

    private void OnScrubMove(object sender, MouseEventArgs e)
    {
        if (scrubFraction is not null && Scrubber.IsMouseCaptured)
        {
            scrubFraction = FractionAt(e);
            RenderProgress();
        }
    }

    private void OnScrubUp(object sender, MouseButtonEventArgs e)
    {
        if (scrubFraction is not { } fraction)
        {
            return;
        }
        scrubFraction = null;
        Scrubber.ReleaseMouseCapture();
        var seconds = fraction * store.DurationSeconds;
        // Show the new position straight away; Spotify's own reading replaces it shortly.
        store.SetPosition(seconds, DateTimeOffset.Now);
        _ = media.SeekAsync(seconds);
        if (!Pill.IsMouseOver)
        {
            collapseTimer.Start();
        }
        e.Handled = true;
    }

    private void OnScrubLostCapture(object sender, MouseEventArgs e) => CancelScrub();

    private void CancelScrub()
    {
        if (scrubFraction is null)
        {
            return;
        }
        scrubFraction = null;
        if (Scrubber.IsMouseCaptured)
        {
            Scrubber.ReleaseMouseCapture();
        }
        RenderProgress();
    }

    private double FractionAt(MouseEventArgs e) =>
        Scrubber.ActualWidth > 0 ? Math.Clamp(e.GetPosition(Scrubber).X / Scrubber.ActualWidth, 0, 1) : 0;

    // Controls.

    private void OnPlayPauseClick(object sender, RoutedEventArgs e) => _ = media.PlayPauseAsync();

    private void OnNextClick(object sender, RoutedEventArgs e) => _ = media.NextAsync();

    private void OnPreviousClick(object sender, RoutedEventArgs e) => _ = media.PreviousAsync();

    private void OnFullScreenClick(object sender, RoutedEventArgs e) => OpenArt();

    // Press and release both on the artwork: a release left over from the click that opened the bar doesn't count.
    private void OnArtMouseDown(object sender, MouseButtonEventArgs e)
    {
        artPressed = openArt is not null;
        e.Handled = artPressed;
    }

    private void OnArtClick(object sender, MouseButtonEventArgs e)
    {
        if (artPressed)
        {
            artPressed = false;
            OpenArt();
        }
    }

    private void OpenArt()
    {
        if (openArt is null)
        {
            return;
        }
        Collapse(animated: false);
        openArt();
    }
}
