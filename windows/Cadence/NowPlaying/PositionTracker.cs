namespace Cadence;

/// <summary>The playback position at a known moment. While playing, the UI extrapolates from it.</summary>
public readonly record struct PositionAnchor(double Seconds, DateTimeOffset At)
{
    /// <summary>The position at <paramref name="now"/>: moving only while playing, never past the end.</summary>
    public double PositionAt(DateTimeOffset now, PlaybackState state, double durationSeconds)
    {
        var seconds = Seconds;
        if (state == PlaybackState.Playing)
        {
            seconds += Math.Max(0, (now - At).TotalSeconds);
        }
        if (durationSeconds > 0)
        {
            seconds = Math.Min(seconds, durationSeconds);
        }
        return Math.Max(0, seconds);
    }
}

/// <summary>
/// Turns Windows' timeline readings into position anchors. Windows only passes on the
/// position when the player updates it, stamped with when that was. Players don't always
/// update it on resume or on a track change, so two cases are corrected:
/// <list type="bullet">
/// <item>Resumed, but the last reading predates the resume: it was taken while paused, so
/// the position held still until the resume.</item>
/// <item>The track changed, but the last reading predates the change: it belongs to the old
/// track, so the new one starts from 0 at the change.</item>
/// <item>A seek was just sent, but the reading predates it: for a moment the seek target wins,
/// so the progress bar doesn't jump back while the player catches up.</item>
/// </list>
/// </summary>
public sealed class PositionTracker
{
    private PlaybackState lastState = PlaybackState.Idle;
    private string? lastTrackKey;
    private DateTimeOffset? resumedAt;
    private DateTimeOffset? trackChangedAt;
    private (string TrackKey, double Seconds, DateTimeOffset At)? seek;

    /// <summary>How long a seek target outranks readings taken before it.</summary>
    public static readonly TimeSpan SeekGrace = TimeSpan.FromSeconds(2);

    /// <summary>A seek to <paramref name="seconds"/> was sent at <paramref name="at"/>.</summary>
    public void NoteSeek(string? trackKey, double seconds, DateTimeOffset at) =>
        seek = trackKey is null || !double.IsFinite(seconds) ? null : (trackKey, Math.Max(0, seconds), at);

    /// <summary>The player refused the seek.</summary>
    public void CancelSeek() => seek = null;

    public PositionAnchor Update(
        PlaybackState state, string? trackKey, double reportedSeconds, DateTimeOffset reportedAt, DateTimeOffset now)
    {
        if (state == PlaybackState.Playing && lastState == PlaybackState.Paused)
        {
            resumedAt = now;
        }
        else if (state != PlaybackState.Playing)
        {
            resumedAt = null;
        }
        if (trackKey is null)
        {
            trackChangedAt = null;
        }
        else if (lastTrackKey is not null && trackKey != lastTrackKey)
        {
            trackChangedAt = now;
        }
        lastState = state;
        lastTrackKey = trackKey;

        // A missing or future timestamp can't be trusted; treat the reading as current.
        var at = reportedAt.Year < 2000 || reportedAt > now ? now : reportedAt;
        var seconds = double.IsFinite(reportedSeconds) ? Math.Max(0, reportedSeconds) : 0;

        if (trackChangedAt is { } changed)
        {
            if (at < changed)
            {
                seconds = 0;
                at = changed;
            }
            else
            {
                trackChangedAt = null;
            }
        }
        if (state == PlaybackState.Playing && resumedAt is { } resumed && at < resumed)
        {
            at = resumed;
        }
        if (seek is { } pending)
        {
            if (trackKey == pending.TrackKey && at < pending.At && now - pending.At < SeekGrace)
            {
                return new PositionAnchor(pending.Seconds, pending.At);
            }
            // A fresh reading, another track, or the player never caught up: back to readings.
            seek = null;
        }
        return new PositionAnchor(seconds, at);
    }

    public void Reset()
    {
        lastState = PlaybackState.Idle;
        lastTrackKey = null;
        resumedAt = null;
        trackChangedAt = null;
        seek = null;
    }
}
