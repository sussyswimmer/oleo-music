using System.Windows.Media.Imaging;

namespace Cadence;

/// <summary>One reading of the player, passed from the media service to the store.</summary>
public sealed record MediaSnapshot(
    long Sequence,
    PlaybackState State,
    Track? Track,
    MediaControls Controls,
    PositionAnchor Position,
    MediaDiagnostics Diagnostics)
{
    /// <summary>Set when the artwork changed in this reading; <see cref="Artwork"/> may then be null (no artwork).</summary>
    public bool ArtworkChanged { get; init; }

    public BitmapSource? Artwork { get; init; }
}

/// <summary>Raw values from Windows, for the "Now playing details" window and the log.</summary>
public sealed record MediaDiagnostics(
    DateTimeOffset ReadAt,
    string Sessions,
    string? FollowedApp,
    string Status,
    string Controls,
    string Timeline,
    string Artwork)
{
    public static MediaDiagnostics Empty { get; } = new(DateTimeOffset.MinValue, "—", null, "—", "—", "—", "—");
}
