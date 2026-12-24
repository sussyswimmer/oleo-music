namespace Cadence;

public enum PlaybackState
{
    /// <summary>Spotify isn't running, or nothing is loaded.</summary>
    Idle,
    Paused,
    Playing,
}

/// <summary>A song as Windows' media controls describe it. There's no Spotify track ID, so title, artist and album identify it.</summary>
public sealed record Track(string Title, string Artist, string Album, double DurationSeconds)
{
    public string Key => $"{Title}\u001f{Artist}\u001f{Album}";
}

/// <summary>Which commands the player accepts right now.</summary>
public sealed record MediaControls(bool CanPlayPause, bool CanNext, bool CanPrevious, bool CanSeek)
{
    public static MediaControls None { get; } = new(false, false, false, false);
}

/// <summary>Windows' playback status values (GlobalSystemMediaTransportControlsSessionPlaybackStatus).</summary>
public enum RawPlaybackStatus
{
    Closed,
    Opened,
    Changing,
    Stopped,
    Playing,
    Paused,
}

public static class PlaybackStateMapper
{
    /// <summary>
    /// Cadence's state from Windows' status. "Changing" is a moment between tracks, so it
    /// keeps the previous state; a player with nothing loaded counts as idle.
    /// </summary>
    public static PlaybackState Map(RawPlaybackStatus status, bool hasTitle, PlaybackState previous) => status switch
    {
        // Playing with no title yet: the track is loading, so nothing changes until it has one.
        RawPlaybackStatus.Playing => hasTitle ? PlaybackState.Playing : previous,
        RawPlaybackStatus.Paused or RawPlaybackStatus.Stopped or RawPlaybackStatus.Opened =>
            hasTitle ? PlaybackState.Paused : PlaybackState.Idle,
        RawPlaybackStatus.Changing => previous != PlaybackState.Idle || !hasTitle ? previous : PlaybackState.Paused,
        _ => PlaybackState.Idle,
    };
}
