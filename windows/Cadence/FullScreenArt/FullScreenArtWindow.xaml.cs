using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Cadence;

/// <summary>
/// Full-screen album art on the main display: a big clock above a huge cover, title and artist
/// below, on a slowly drifting background in the cover's colours. Controls appear when the
/// mouse moves. Esc closes, Space plays or pauses, ← and → skip.
/// </summary>
public partial class FullScreenArtWindow : Window
{
    private static readonly TimeSpan ControlsVisibleFor = TimeSpan.FromSeconds(3);
    private static readonly Duration FadeDuration = new(TimeSpan.FromMilliseconds(250));

    private readonly NowPlayingStore store;
    private readonly AppSettings settings;
    private readonly MediaSessionService media;
    private readonly SessionState session;
    private readonly DispatcherTimer clockTimer = new();
    // Only runs while playing and on screen; the bar moves a few pixels a second at most.
    private readonly DispatcherTimer progressTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer idleTimer = new() { Interval = ControlsVisibleFor };

    private BitmapSource? shownArtwork;
    private string? shownTrackKey;
    private bool controlsShown;
    private Point? lastMouse;
    private double coverSize;

    public FullScreenArtWindow(NowPlayingStore store, AppSettings settings, MediaSessionService media, SessionState session)
    {
        InitializeComponent();
        this.store = store;
        this.settings = settings;
        this.media = media;
        this.session = session;

        // Start on the main display; maximizing then fills it, taskbar included.
        var area = SystemParameters.WorkArea;
        Left = area.Left;
        Top = area.Top;
        Width = Math.Min(800, area.Width);
        Height = Math.Min(600, area.Height);
        SourceInitialized += (_, _) => WindowState = WindowState.Maximized;

        clockTimer.Tick += (_, _) =>
        {
            clockTimer.Stop();
            RenderClock();
            ScheduleClock();
        };
        progressTimer.Tick += (_, _) => RenderProgress();
        idleTimer.Tick += (_, _) => OnIdle();

        store.Changed += OnStoreChanged;
        settings.PropertyChanged += OnSettingChanged;
        session.Changed += OnActivityChanged;
        IsVisibleChanged += (_, _) => OnActivityChanged(this, EventArgs.Empty);
        StateChanged += (_, _) => OnActivityChanged(this, EventArgs.Empty);
        SizeChanged += (_, _) => Layout();
        Closed += (_, _) =>
        {
            store.Changed -= OnStoreChanged;
            settings.PropertyChanged -= OnSettingChanged;
            session.Changed -= OnActivityChanged;
            clockTimer.Stop();
            progressTimer.Stop();
            idleTimer.Stop();
            Ambient.Active = false;
            Mouse.OverrideCursor = null;
        };
        Loaded += (_, _) => ShowControls();

        Render();
        RenderClock();
    }

    /// <summary>On screen and someone can see it: only then do timers and the background run.</summary>
    private bool IsOnScreen => IsVisible && WindowState != WindowState.Minimized && session.IsScreenInUse;

    private void OnStoreChanged(object? sender, EventArgs e) => Render();

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.ShowClockSeconds))
        {
            RenderClock();
            ScheduleClock();
        }
    }

    private void OnActivityChanged(object? sender, EventArgs e)
    {
        Ambient.Active = IsOnScreen;
        if (IsOnScreen)
        {
            RenderClock();
            ScheduleClock();
        }
        else
        {
            clockTimer.Stop();
        }
        UpdateProgressTimer();
    }

    private void Render()
    {
        var track = store.Track;
        var hasTrack = track is not null && store.State != PlaybackState.Idle;
        NowPlaying.Visibility = hasTrack ? Visibility.Visible : Visibility.Collapsed;

        if (track?.Key != shownTrackKey)
        {
            shownTrackKey = track?.Key;
            TrackTextLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(400))));
        }
        TitleText.Text = track?.Title ?? "";
        ArtistText.Text = track?.Artist ?? "";

        if (!ReferenceEquals(store.Artwork, shownArtwork))
        {
            shownArtwork = store.Artwork;
            ShowArtwork(shownArtwork);
            Ambient.SetPalette(ArtworkPalette.From(shownArtwork));
        }

        Ambient.Motion = store.State switch
        {
            PlaybackState.Playing => AmbientMotion.Flowing,
            PlaybackState.Paused => AmbientMotion.Slow,
            _ => AmbientMotion.Still,
        };

        var playing = store.State == PlaybackState.Playing;
        PlayPauseButton.Content = playing ? "\uE769" : "\uE768";
        PlayPauseButton.ToolTip = playing ? "Pause (Space)" : "Play (Space)";
        PlayPauseButton.IsEnabled = store.Controls.CanPlayPause;
        PreviousButton.IsEnabled = store.Controls.CanPrevious;
        NextButton.IsEnabled = store.Controls.CanNext;

        RenderProgress();
        UpdateProgressTimer();
    }

    /// <summary>The new cover fades in over the old one.</summary>
    private void ShowArtwork(BitmapSource? artwork)
    {
        PlaceholderGlyph.Visibility = artwork is null ? Visibility.Visible : Visibility.Collapsed;
        if (artwork is null)
        {
            // Both layers, or the previous cover would stay up over the placeholder.
            CoverFront.BeginAnimation(OpacityProperty, null);
            CoverBack.Background = null;
            CoverFront.Background = null;
            return;
        }
        CoverBack.Background = CoverFront.Background;
        var brush = new ImageBrush(artwork) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        CoverFront.Background = brush;
        var fadeIn = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(500)));
        fadeIn.Completed += (_, _) =>
        {
            if (ReferenceEquals(CoverFront.Background, brush))
            {
                CoverBack.Background = null;
            }
        };
        CoverFront.BeginAnimation(OpacityProperty, fadeIn);
    }

    /// <summary>Sizes follow the screen height, as on the Mac: the cover is half of it.</summary>
    private void Layout()
    {
        var height = ActualHeight;
        if (height <= 0)
        {
            return;
        }
        coverSize = Math.Round(height * 0.5);
        var spacing = Math.Round(height * 0.035);
        var clockSize = height * 0.1;

        TimeText.FontSize = clockSize;
        DateText.FontSize = Math.Max(12, clockSize * 0.2);
        DateText.Margin = new Thickness(0, 0, 0, -clockSize * 0.04);
        NowPlaying.Margin = new Thickness(0, spacing, 0, 0);

        var radius = new CornerRadius(coverSize * 0.04);
        foreach (var layer in new[] { CoverShadow, CoverPlaceholder, CoverBack, CoverFront })
        {
            layer.CornerRadius = radius;
        }
        Cover.Width = Cover.Height = coverSize;
        PlaceholderGlyph.FontSize = coverSize * 0.2;

        TrackTextLayer.Margin = new Thickness(0, spacing, 0, 0);
        TitleText.FontSize = Math.Max(16, height * 0.03);
        ArtistText.FontSize = Math.Max(14, height * 0.024);
        TitleText.MaxWidth = ArtistText.MaxWidth = coverSize;

        Progress.Width = coverSize;
        Progress.Margin = new Thickness(0, spacing * 0.8, 0, 0);
        Controls.Margin = new Thickness(0, spacing * 0.6, 0, 0);
        RenderProgress();
    }

    private void RenderClock()
    {
        var now = DateTime.Now;
        var format = CultureInfo.CurrentCulture.DateTimeFormat;
        DateText.Text = $"{now.ToString("dddd", CultureInfo.CurrentCulture)}, {now.ToString(format.MonthDayPattern, CultureInfo.CurrentCulture)}";
        var pattern = Formatting.ClockPattern(settings.ShowClockSeconds ? format.LongTimePattern : format.ShortTimePattern);
        TimeText.Text = now.ToString(pattern, CultureInfo.CurrentCulture);
    }

    /// <summary>Wakes just after the next minute (or second) turns over, not on a fixed beat.</summary>
    private void ScheduleClock()
    {
        clockTimer.Stop();
        if (!IsOnScreen)
        {
            return;
        }
        var now = DateTime.Now;
        var untilNext = settings.ShowClockSeconds
            ? TimeSpan.FromMilliseconds(1000 - now.Millisecond)
            : TimeSpan.FromSeconds(60 - now.Second) - TimeSpan.FromMilliseconds(now.Millisecond);
        clockTimer.Interval = untilNext + TimeSpan.FromMilliseconds(20);
        clockTimer.Start();
    }

    private void UpdateProgressTimer()
    {
        var run = IsOnScreen && store.State == PlaybackState.Playing && store.DurationSeconds > 0;
        if (run && !progressTimer.IsEnabled)
        {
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
        var fraction = duration > 0 ? Math.Clamp(store.CurrentPosition(DateTimeOffset.Now) / duration, 0, 1) : 0;
        ProgressFill.Width = Math.Round(coverSize * fraction, 1);
    }

    // Controls and cursor: shown while the mouse moves, hidden after a few still seconds.

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        // Ignore the tiny moves Windows reports when nothing really moved.
        var position = e.GetPosition(this);
        if (lastMouse is { } last && (position - last).Length < 3)
        {
            return;
        }
        lastMouse = position;
        ShowControls();
    }

    private void ShowControls()
    {
        Mouse.OverrideCursor = null;
        idleTimer.Stop();
        idleTimer.Start();
        if (controlsShown)
        {
            return;
        }
        controlsShown = true;
        foreach (var element in new FrameworkElement[] { Controls, CloseButton })
        {
            element.IsHitTestVisible = true;
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(1, FadeDuration));
        }
    }

    private void OnIdle()
    {
        if (Controls.IsMouseOver || CloseButton.IsMouseOver)
        {
            return; // Check again later; the timer keeps running.
        }
        idleTimer.Stop();
        controlsShown = false;
        foreach (var element in new FrameworkElement[] { Controls, CloseButton })
        {
            element.IsHitTestVisible = false;
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, FadeDuration));
        }
        if (IsOnScreen && IsMouseOver)
        {
            Mouse.OverrideCursor = Cursors.None;
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        // Never leave the pointer hidden over another app.
        Mouse.OverrideCursor = null;
        base.OnDeactivated(e);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                Close();
                break;
            case Key.Space:
                _ = media.PlayPauseAsync();
                break;
            case Key.Left:
                _ = media.PreviousAsync();
                break;
            case Key.Right:
                _ = media.NextAsync();
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    private void OnPlayPauseClick(object sender, RoutedEventArgs e) => _ = media.PlayPauseAsync();

    private void OnPreviousClick(object sender, RoutedEventArgs e) => _ = media.PreviousAsync();

    private void OnNextClick(object sender, RoutedEventArgs e) => _ = media.NextAsync();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
