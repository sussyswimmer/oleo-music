using System.IO;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Storage.Streams;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Cadence;

/// <summary>
/// Follows Spotify through Windows' media controls (the same source as the volume flyout's
/// media panel) and sends it commands.
/// <list type="bullet">
/// <item>It only ever talks to a Spotify session that already exists, so it can't start Spotify.</item>
/// <item>Event-driven, no polling. Bursts of events are settled for 100 ms, then read once.</item>
/// <item>All reads happen off the UI thread, one at a time; results go to <see cref="NowPlayingStore"/> on the UI thread.</item>
/// </list>
/// </summary>
public sealed class MediaSessionService : IDisposable
{
    private static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(100);
    // Reads happen one at a time, so one that never finishes would freeze everything after it.
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(2);

    private readonly NowPlayingStore store;
    private readonly Dispatcher dispatcher;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly object pendingLock = new();
    private readonly PositionTracker tracker = new();

    // Written only while holding `gate`.
    private SessionManager? manager;
    private Session? session;
    private string sessionList = "";
    private PlaybackState lastState = PlaybackState.Idle;
    private Track? lastTrack;
    private string? artworkTrackKey;
    private string? artworkHash;
    private string artworkDescription = "none";
    private string lastLogged = "";
    private bool followedOnce;

    private CancellationTokenSource? pendingRefresh;
    private long sequence;
    private long timelineStartTicks;
    private volatile bool propertiesDirty = true;
    private volatile bool disposed;

    public MediaSessionService(NowPlayingStore store, Dispatcher dispatcher)
    {
        this.store = store;
        this.dispatcher = dispatcher;
    }

    /// <summary>Connects to Windows' media controls and starts following Spotify.</summary>
    public Task StartAsync() => Task.Run(StartCoreAsync);

    public Task<bool> PlayPauseAsync() => SendAsync("play/pause", s => s.TryTogglePlayPauseAsync());

    public Task<bool> NextAsync() => SendAsync("next", s => s.TrySkipNextAsync());

    public Task<bool> PreviousAsync() => SendAsync("previous", s => s.TrySkipPreviousAsync());

    /// <summary>Seeks to <paramref name="seconds"/> from the start of the track.</summary>
    public async Task<bool> SeekAsync(double seconds)
    {
        await WithGateAsync(() => tracker.NoteSeek(lastTrack?.Key, seconds, DateTimeOffset.Now)).ConfigureAwait(false);
        var target = TimeSpan.FromTicks(Interlocked.Read(ref timelineStartTicks)) + TimeSpan.FromSeconds(Math.Max(0, seconds));
        var accepted = await SendAsync("seek", s => s.TryChangePlaybackPositionAsync(target.Ticks)).ConfigureAwait(false);
        if (!accepted)
        {
            await WithGateAsync(tracker.CancelSeek).ConfigureAwait(false);
        }
        // Either way, read the real position back: it replaces the bar's optimistic one.
        ScheduleRefresh();
        return accepted;
    }

    private async Task WithGateAsync(Action action)
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            action();
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose()
    {
        disposed = true;
        lock (pendingLock)
        {
            pendingRefresh?.Cancel();
        }
        try
        {
            if (manager is { } current)
            {
                current.SessionsChanged -= OnSessionsChanged;
            }
        }
        catch (Exception exception)
        {
            Log.Warn($"Couldn't unsubscribe from media sessions: {exception.Message}");
        }
        Detach(Volatile.Read(ref session));
    }

    private async Task StartCoreAsync()
    {
        SessionManager requested;
        try
        {
            requested = await SessionManager.RequestAsync();
        }
        catch (Exception exception)
        {
            Log.Error("Windows media controls aren't available", exception);
            await dispatcher.InvokeAsync(store.SetMediaControlsUnavailable);
            return;
        }

        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed)
            {
                return;
            }
            manager = requested;
            manager.SessionsChanged += OnSessionsChanged;
        }
        finally
        {
            gate.Release();
        }
        await FollowSpotifyAsync().ConfigureAwait(false);
    }

    private static bool IsSpotify(Session candidate) =>
        candidate.SourceAppUserModelId?.Contains("Spotify", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Picks Spotify's session out of all media sessions and subscribes to it.</summary>
    private async Task FollowSpotifyAsync()
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed || manager is null)
            {
                return;
            }
            var sessions = manager.GetSessions();
            var list = string.Join(", ", sessions.Select(s => s.SourceAppUserModelId));
            if (list != sessionList)
            {
                sessionList = list;
                Log.Info($"Media sessions: {(list.Length > 0 ? list : "none")}");
            }
            var spotify = sessions
                .Where(IsSpotify)
                .OrderByDescending(s => s.GetPlaybackInfo()?.PlaybackStatus == Status.Playing)
                .FirstOrDefault();
            // The first time through always reads, so the store gets a reading even with Spotify closed.
            if (ReferenceEquals(spotify, session) && followedOnce)
            {
                return;
            }
            followedOnce = true;
            Detach(session);
            Volatile.Write(ref session, spotify);
            Attach(spotify);
            propertiesDirty = true;
            Log.Info(spotify is null
                ? "No Spotify media session (Spotify isn't running, or hasn't played anything yet)"
                : $"Following {spotify.SourceAppUserModelId}");
        }
        catch (Exception exception)
        {
            Log.Error("Couldn't list media sessions", exception);
            return;
        }
        finally
        {
            gate.Release();
        }
        await RefreshAsync().ConfigureAwait(false);
    }

    private void Attach(Session? target)
    {
        if (target is null)
        {
            return;
        }
        target.MediaPropertiesChanged += OnMediaPropertiesChanged;
        target.PlaybackInfoChanged += OnPlaybackInfoChanged;
        target.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
    }

    private void Detach(Session? target)
    {
        if (target is null)
        {
            return;
        }
        try
        {
            target.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            target.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            target.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
        }
        catch (Exception exception)
        {
            // The session may already be gone with its app.
            Log.Warn($"Couldn't unsubscribe from a media session: {exception.Message}");
        }
    }

    private void OnSessionsChanged(SessionManager sender, Windows.Media.Control.SessionsChangedEventArgs args) =>
        _ = FollowSpotifyAsync();

    private void OnMediaPropertiesChanged(Session sender, Windows.Media.Control.MediaPropertiesChangedEventArgs args)
    {
        propertiesDirty = true;
        ScheduleRefresh();
    }

    private void OnPlaybackInfoChanged(Session sender, Windows.Media.Control.PlaybackInfoChangedEventArgs args) =>
        ScheduleRefresh();

    private void OnTimelinePropertiesChanged(Session sender, Windows.Media.Control.TimelinePropertiesChangedEventArgs args) =>
        ScheduleRefresh();

    /// <summary>Reads the player once things settle: each new event restarts the 100 ms wait.</summary>
    private void ScheduleRefresh()
    {
        var next = new CancellationTokenSource();
        lock (pendingLock)
        {
            pendingRefresh?.Cancel();
            pendingRefresh = next;
        }
        _ = RefreshAfterSettlingAsync(next.Token);
    }

    private async Task RefreshAfterSettlingAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(SettleDelay, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        await RefreshAsync().ConfigureAwait(false);
    }

    private async Task RefreshAsync()
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (disposed)
            {
                return;
            }
            var readAt = DateTimeOffset.Now;
            var snapshot = session is { } current
                ? await ReadAsync(current, readAt).ConfigureAwait(false)
                : IdleSnapshot(readAt);
            LogChanges(snapshot);
            _ = dispatcher.InvokeAsync(() => store.Apply(snapshot));
        }
        catch (Exception exception)
        {
            // Usually Spotify quitting mid-read; the session list update that follows sorts it out.
            Log.Warn($"Couldn't read Spotify's state: {exception.Message}");
            propertiesDirty = true;
        }
        finally
        {
            gate.Release();
        }
    }

    private MediaSnapshot IdleSnapshot(DateTimeOffset readAt)
    {
        tracker.Reset();
        lastState = PlaybackState.Idle;
        lastTrack = null;
        artworkTrackKey = null;
        artworkHash = null;
        artworkDescription = "none";
        Interlocked.Exchange(ref timelineStartTicks, 0);
        var diagnostics = new MediaDiagnostics(readAt, SessionListText, null, "no Spotify session", "—", "—", "—");
        return new MediaSnapshot(Interlocked.Increment(ref sequence), PlaybackState.Idle, null, MediaControls.None, default, diagnostics)
        {
            ArtworkChanged = true,
        };
    }

    private async Task<MediaSnapshot> ReadAsync(Session current, DateTimeOffset readAt)
    {
        // Cleared before reading, so a change that lands mid-read marks it again.
        var propertiesChanged = propertiesDirty;
        propertiesDirty = false;

        var properties = await current.TryGetMediaPropertiesAsync().AsTask().WaitAsync(ReadTimeout).ConfigureAwait(false);
        var info = current.GetPlaybackInfo();
        var timeline = current.GetTimelineProperties();

        var title = properties?.Title ?? "";
        var raw = ToRaw(info?.PlaybackStatus);
        var state = PlaybackStateMapper.Map(raw, title.Length > 0, lastState);
        var duration = timeline is null ? 0 : Math.Max(0, (timeline.EndTime - timeline.StartTime).TotalSeconds);
        var track = state == PlaybackState.Idle
            ? null
            : title.Length > 0
                ? new Track(title, properties?.Artist ?? "", properties?.AlbumTitle ?? "", duration)
                : lastTrack;
        lastState = state;
        lastTrack = track;

        var controls = info?.Controls is { } c
            ? new MediaControls(
                c.IsPlayPauseToggleEnabled || c.IsPlayEnabled || c.IsPauseEnabled,
                c.IsNextEnabled,
                c.IsPreviousEnabled,
                c.IsPlaybackPositionEnabled)
            : MediaControls.None;

        var start = timeline?.StartTime ?? TimeSpan.Zero;
        Interlocked.Exchange(ref timelineStartTicks, start.Ticks);
        var reportedSeconds = timeline is null ? 0 : (timeline.Position - start).TotalSeconds;
        var anchor = tracker.Update(state, track?.Key, reportedSeconds, timeline?.LastUpdatedTime ?? readAt, readAt);

        var artworkChanged = false;
        BitmapSource? artwork = null;
        if (track is null)
        {
            artworkChanged = artworkTrackKey is not null;
            artworkTrackKey = null;
            artworkHash = null;
            artworkDescription = "none";
        }
        else if (propertiesChanged || track.Key != artworkTrackKey)
        {
            var bytes = await ReadThumbnailAsync(properties?.Thumbnail).ConfigureAwait(false);
            var hash = bytes is null ? null : Convert.ToHexString(SHA256.HashData(bytes));
            // Spotify can announce a new track before its new cover; the cover's own change fixes it up.
            if (track.Key != artworkTrackKey || hash != artworkHash)
            {
                artwork = bytes is null ? null : ArtworkDecoder.Decode(bytes);
                artworkChanged = true;
                artworkTrackKey = track.Key;
                artworkHash = hash;
                artworkDescription = artwork is null ? "none" : $"{artwork.PixelWidth} × {artwork.PixelHeight} px";
            }
        }

        var diagnostics = new MediaDiagnostics(
            readAt,
            SessionListText,
            current.SourceAppUserModelId,
            $"{raw} → {state}",
            $"play/pause {YesNo(controls.CanPlayPause)}, next {YesNo(controls.CanNext)}, previous {YesNo(controls.CanPrevious)}, seek {YesNo(controls.CanSeek)}",
            timeline is null
                ? "none"
                : $"start {timeline.StartTime:c}, end {timeline.EndTime:c}, position {timeline.Position:c}, updated {timeline.LastUpdatedTime.ToLocalTime():HH:mm:ss.fff}",
            artworkDescription);
        return new MediaSnapshot(Interlocked.Increment(ref sequence), state, track, controls, anchor, diagnostics)
        {
            ArtworkChanged = artworkChanged,
            Artwork = artwork,
        };
    }

    private static async Task<byte[]?> ReadThumbnailAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null)
        {
            return null;
        }
        try
        {
            using IRandomAccessStream stream = await reference.OpenReadAsync().AsTask().WaitAsync(ReadTimeout).ConfigureAwait(false);
            using var input = WindowsRuntimeStreamExtensions.AsStreamForRead(stream);
            using var memory = new MemoryStream();
            using var timeout = new CancellationTokenSource(ReadTimeout);
            await input.CopyToAsync(memory, timeout.Token).ConfigureAwait(false);
            return memory.Length > 0 ? memory.ToArray() : null;
        }
        catch (Exception exception)
        {
            Log.Warn($"Couldn't read the album art: {exception.Message}");
            return null;
        }
    }

    private async Task<bool> SendAsync(string command, Func<Session, IAsyncOperation<bool>> send)
    {
        // Never starts Spotify: commands only go to a session that already exists.
        if (Volatile.Read(ref session) is not { } current)
        {
            return false;
        }
        try
        {
            var accepted = await Task.Run(async () => await send(current)).ConfigureAwait(false);
            if (!accepted)
            {
                Log.Warn($"Spotify didn't accept {command}");
            }
            return accepted;
        }
        catch (Exception exception)
        {
            Log.Error($"Couldn't send {command} to Spotify", exception);
            return false;
        }
    }

    private string SessionListText => sessionList.Length > 0 ? sessionList : "none";

    private void LogChanges(MediaSnapshot snapshot)
    {
        var track = snapshot.Track is { } t ? $"\"{t.Title}\" by {t.Artist}, {Formatting.PlaybackTime(t.DurationSeconds)}" : "nothing";
        var summary = $"{snapshot.State}: {track}; position {Formatting.PlaybackTime(snapshot.Position.Seconds)} " +
            $"as of {snapshot.Position.At.ToLocalTime():HH:mm:ss.fff} ({snapshot.Diagnostics.Timeline})";
        if (summary != lastLogged)
        {
            lastLogged = summary;
            Log.Info(summary);
        }
    }

    private static string YesNo(bool value) => value ? "yes" : "no";

    private static RawPlaybackStatus ToRaw(Status? status) => status switch
    {
        Status.Opened => RawPlaybackStatus.Opened,
        Status.Changing => RawPlaybackStatus.Changing,
        Status.Stopped => RawPlaybackStatus.Stopped,
        Status.Playing => RawPlaybackStatus.Playing,
        Status.Paused => RawPlaybackStatus.Paused,
        _ => RawPlaybackStatus.Closed,
    };
}
