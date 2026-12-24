using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;

namespace Cadence;

/// <summary>
/// The single source of truth for what Spotify is playing. <see cref="MediaSessionService"/>
/// writes to it; every window reads from it. UI thread only.
/// </summary>
public sealed class NowPlayingStore : INotifyPropertyChanged
{
    private long lastSequence = -1;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised once after each reading, after the individual property changes.</summary>
    public event EventHandler? Changed;

    public PlaybackState State { get; private set; } = PlaybackState.Idle;

    public Track? Track { get; private set; }

    /// <summary>Artwork for <see cref="Track"/>, or null if it has none.</summary>
    public BitmapSource? Artwork { get; private set; }

    public MediaControls Controls { get; private set; } = MediaControls.None;

    public PositionAnchor Position { get; private set; }

    /// <summary>When playback paused; null unless paused.</summary>
    public DateTimeOffset? PausedSince { get; private set; }

    public MediaDiagnostics Diagnostics { get; private set; } = MediaDiagnostics.Empty;

    /// <summary>Windows' media controls couldn't be reached at all.</summary>
    public bool MediaControlsUnavailable { get; private set; }

    public double DurationSeconds => Track?.DurationSeconds ?? 0;

    public double CurrentPosition(DateTimeOffset now) => Position.PositionAt(now, State, DurationSeconds);

    public void Apply(MediaSnapshot snapshot)
    {
        // Readings can arrive out of order; never let an older one win.
        if (snapshot.Sequence <= lastSequence)
        {
            return;
        }
        lastSequence = snapshot.Sequence;

        if (snapshot.State != PlaybackState.Paused)
        {
            PausedSince = null;
        }
        else if (State != PlaybackState.Paused)
        {
            PausedSince = snapshot.Diagnostics.ReadAt;
        }

        Set(State, snapshot.State, v => State = v, nameof(State));
        Set(Track, snapshot.Track, v => Track = v, nameof(Track));
        Set(Controls, snapshot.Controls, v => Controls = v, nameof(Controls));
        Set(Position, snapshot.Position, v => Position = v, nameof(Position));
        Diagnostics = snapshot.Diagnostics;
        OnPropertyChanged(nameof(Diagnostics));
        if (snapshot.ArtworkChanged || snapshot.Track is null)
        {
            Set(Artwork, snapshot.Track is null ? null : snapshot.Artwork, v => Artwork = v, nameof(Artwork));
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>After a seek is accepted, so the progress bar doesn't jump back while Spotify catches up.</summary>
    public void SetPosition(double seconds, DateTimeOffset at)
    {
        Position = new PositionAnchor(seconds, at);
        OnPropertyChanged(nameof(Position));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetMediaControlsUnavailable()
    {
        MediaControlsUnavailable = true;
        OnPropertyChanged(nameof(MediaControlsUnavailable));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Set<T>(T current, T value, Action<T> store, string name)
    {
        if (EqualityComparer<T>.Default.Equals(current, value))
        {
            return;
        }
        store(value);
        OnPropertyChanged(name);
    }

    private void OnPropertyChanged([CallerMemberName] string name = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
