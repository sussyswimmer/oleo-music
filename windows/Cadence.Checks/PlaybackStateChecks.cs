namespace Cadence.Checks;

public static class PlaybackStateChecks
{
    public static void Run()
    {
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Playing, true, PlaybackState.Idle) == PlaybackState.Playing, "playing");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Paused, true, PlaybackState.Playing) == PlaybackState.Paused, "paused");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Stopped, true, PlaybackState.Playing) == PlaybackState.Paused, "stopped with a track shows as paused");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Paused, false, PlaybackState.Playing) == PlaybackState.Idle, "nothing loaded is idle");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Closed, true, PlaybackState.Playing) == PlaybackState.Idle, "closed is idle");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Changing, true, PlaybackState.Playing) == PlaybackState.Playing, "changing keeps playing");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Changing, false, PlaybackState.Paused) == PlaybackState.Paused, "changing keeps paused");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Changing, true, PlaybackState.Idle) == PlaybackState.Paused, "changing from idle with a track: paused");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Playing, false, PlaybackState.Paused) == PlaybackState.Paused, "playing without a title yet keeps the previous state");
        Check.That(PlaybackStateMapper.Map(RawPlaybackStatus.Opened, true, PlaybackState.Idle) == PlaybackState.Paused, "opened with a track: paused");

        var track = new Track("Song", "Artist", "Album", 200);
        Check.That(track.Key == new Track("Song", "Artist", "Album", 201).Key, "a track's identity ignores its length");
        Check.That(track.Key != new Track("Song", "Artist", "Other album", 200).Key, "same song on another album is another track");
    }
}
