namespace Cadence.Checks;

public static class PositionChecks
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    public static void Run()
    {
        Extrapolation();
        Readings();
        Resume();
        TrackChange();
        Seek();
    }

    private static void Seek()
    {
        var seekAt = T0.AddSeconds(30);
        PositionTracker Seeked()
        {
            var tracker = new PositionTracker();
            tracker.Update(PlaybackState.Playing, "a", 20, T0.AddSeconds(10), T0.AddSeconds(29));
            tracker.NoteSeek("a", 120, seekAt);
            return tracker;
        }

        var anchor = Seeked().Update(PlaybackState.Playing, "a", 20, T0.AddSeconds(10), seekAt.AddSeconds(0.1));
        Check.That(anchor == new PositionAnchor(120, seekAt), "a reading from before the seek doesn't drag the bar back");

        anchor = Seeked().Update(PlaybackState.Playing, "a", 121, seekAt.AddSeconds(0.5), seekAt.AddSeconds(0.6));
        Check.That(anchor == new PositionAnchor(121, seekAt.AddSeconds(0.5)), "a reading from after the seek is used as is");

        var tracker = Seeked();
        tracker.Update(PlaybackState.Playing, "a", 121, seekAt.AddSeconds(0.5), seekAt.AddSeconds(0.6));
        anchor = tracker.Update(PlaybackState.Playing, "a", 20, T0.AddSeconds(10), seekAt.AddSeconds(0.7));
        Check.That(anchor.Seconds == 20, "once a fresh reading arrived, the seek is forgotten");

        anchor = Seeked().Update(PlaybackState.Playing, "a", 20, T0.AddSeconds(10), seekAt + PositionTracker.SeekGrace + TimeSpan.FromSeconds(0.1));
        Check.That(anchor.Seconds == 20, "a seek the player never confirms expires");

        anchor = Seeked().Update(PlaybackState.Playing, "b", 0, seekAt.AddSeconds(0.2), seekAt.AddSeconds(0.3));
        Check.That(anchor.Seconds == 0, "a seek doesn't carry over to the next track");

        tracker = Seeked();
        tracker.CancelSeek();
        anchor = tracker.Update(PlaybackState.Playing, "a", 20, T0.AddSeconds(10), seekAt.AddSeconds(0.1));
        Check.That(anchor.Seconds == 20, "a refused seek is dropped");

        anchor = Seeked().Update(PlaybackState.Paused, "a", 20, T0.AddSeconds(10), seekAt.AddSeconds(0.1));
        Check.That(anchor.PositionAt(seekAt.AddSeconds(1), PlaybackState.Paused, 300) == 120, "seeking while paused holds at the target");

        tracker = new PositionTracker();
        tracker.NoteSeek(null, 50, seekAt);
        anchor = tracker.Update(PlaybackState.Playing, "a", 20, T0.AddSeconds(10), seekAt.AddSeconds(0.1));
        Check.That(anchor.Seconds == 20, "a seek with no track is ignored");
    }

    private static void Extrapolation()
    {
        var anchor = new PositionAnchor(10, T0);
        Check.Near(anchor.PositionAt(T0.AddSeconds(5), PlaybackState.Playing, 200), 15, 1e-9, "playing moves on from the anchor");
        Check.Near(anchor.PositionAt(T0.AddSeconds(5), PlaybackState.Paused, 200), 10, 1e-9, "paused holds still");
        Check.Near(anchor.PositionAt(T0.AddSeconds(500), PlaybackState.Playing, 200), 200, 1e-9, "never past the end");
        Check.Near(anchor.PositionAt(T0.AddSeconds(-5), PlaybackState.Playing, 200), 10, 1e-9, "a clock earlier than the anchor doesn't go backwards");
        Check.Near(anchor.PositionAt(T0.AddSeconds(500), PlaybackState.Playing, 0), 510, 1e-9, "no duration, no cap");
        Check.Near(new PositionAnchor(-3, T0).PositionAt(T0, PlaybackState.Paused, 100), 0, 1e-9, "never negative");
    }

    private static void Readings()
    {
        var tracker = new PositionTracker();
        var anchor = tracker.Update(PlaybackState.Playing, "a", 30, T0.AddSeconds(-20), T0);
        Check.That(anchor == new PositionAnchor(30, T0.AddSeconds(-20)), "first reading: trusted as stamped, even mid-song");

        anchor = new PositionTracker().Update(PlaybackState.Playing, "a", 30, T0.AddSeconds(20), T0);
        Check.That(anchor.At == T0, "a timestamp in the future counts as now");

        anchor = new PositionTracker().Update(PlaybackState.Playing, "a", 30, default, T0);
        Check.That(anchor.At == T0, "a missing timestamp counts as now");

        anchor = new PositionTracker().Update(PlaybackState.Playing, "a", double.NaN, T0, T0);
        Check.That(anchor.Seconds == 0, "an invalid position counts as 0");
    }

    private static void Resume()
    {
        var tracker = new PositionTracker();
        tracker.Update(PlaybackState.Paused, "a", 60, T0, T0);
        var anchor = tracker.Update(PlaybackState.Playing, "a", 60, T0, T0.AddMinutes(10));
        Check.That(anchor == new PositionAnchor(60, T0.AddMinutes(10)), "resumed with a reading from the pause: held still until the resume");
        Check.Near(anchor.PositionAt(T0.AddMinutes(10).AddSeconds(3), PlaybackState.Playing, 300), 63, 1e-9, "then moves on from the resume");

        anchor = tracker.Update(PlaybackState.Playing, "a", 61, T0.AddMinutes(10).AddSeconds(1), T0.AddMinutes(10).AddSeconds(2));
        Check.That(anchor == new PositionAnchor(61, T0.AddMinutes(10).AddSeconds(1)), "a fresh reading after the resume is used as is");

        var other = new PositionTracker();
        other.Update(PlaybackState.Playing, "a", 60, T0, T0);
        anchor = other.Update(PlaybackState.Playing, "a", 60, T0, T0.AddSeconds(30));
        Check.That(anchor.At == T0, "playing all along: no resume correction");
    }

    private static void TrackChange()
    {
        var tracker = new PositionTracker();
        tracker.Update(PlaybackState.Playing, "a", 170, T0, T0.AddSeconds(5));
        var anchor = tracker.Update(PlaybackState.Playing, "b", 170, T0, T0.AddSeconds(10));
        Check.That(anchor == new PositionAnchor(0, T0.AddSeconds(10)), "new track with the old track's reading: starts at 0 from the change");

        anchor = tracker.Update(PlaybackState.Playing, "b", 2, T0.AddSeconds(11), T0.AddSeconds(12));
        Check.That(anchor == new PositionAnchor(2, T0.AddSeconds(11)), "then the new track's own reading takes over");

        anchor = tracker.Update(PlaybackState.Playing, "b", 2, T0.AddSeconds(11), T0.AddSeconds(20));
        Check.That(anchor == new PositionAnchor(2, T0.AddSeconds(11)), "and the change is forgotten after that");

        var fresh = new PositionTracker();
        fresh.Update(PlaybackState.Playing, "a", 170, T0, T0.AddSeconds(5));
        anchor = fresh.Update(PlaybackState.Playing, "b", 0, T0.AddSeconds(10), T0.AddSeconds(10));
        Check.That(anchor == new PositionAnchor(0, T0.AddSeconds(10)), "new track with its own reading: used as is");

        var restarted = new PositionTracker();
        restarted.Update(PlaybackState.Playing, "a", 50, T0, T0);
        restarted.Update(PlaybackState.Idle, null, 0, T0, T0.AddSeconds(1));
        anchor = restarted.Update(PlaybackState.Playing, "b", 40, T0.AddSeconds(2), T0.AddSeconds(3));
        Check.That(anchor == new PositionAnchor(40, T0.AddSeconds(2)), "after going idle, the next track isn't treated as a change");

        restarted.Reset();
        anchor = restarted.Update(PlaybackState.Playing, "c", 40, T0, T0.AddSeconds(30));
        Check.That(anchor.At == T0, "reset forgets the previous track");
    }
}
