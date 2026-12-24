using System.Text.Json;

namespace Cadence;

/// <summary>What's saved in %APPDATA%\Cadence\settings.json.</summary>
public sealed class SettingsData
{
    public const double DefaultHoverDelaySeconds = 0.12;
    public const double MaxHoverDelaySeconds = 0.5;

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>The player bar at the top of the screen.</summary>
    public bool PlayerBarEnabled { get; set; } = true;

    /// <summary>How long the pointer rests on the bar before it opens.</summary>
    public double HoverDelaySeconds { get; set; } = DefaultHoverDelaySeconds;

    public bool ShowTitleWhenCollapsed { get; set; } = true;

    public bool DimArtworkWhenPaused { get; set; } = true;

    /// <summary>Hide the bar while a game, video or slideshow fills the screen.</summary>
    public bool HideOverFullScreenApps { get; set; } = true;

    public bool ShowClockSeconds { get; set; }

    /// <summary>Settings from saved JSON. Missing, unreadable or out-of-range values fall back to defaults.</summary>
    public static SettingsData Parse(string? json)
    {
        SettingsData? data = null;
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                data = JsonSerializer.Deserialize<SettingsData>(json, JsonOptions);
            }
            catch (JsonException)
            {
            }
        }
        data ??= new SettingsData();
        data.HoverDelaySeconds = ClampHoverDelay(data.HoverDelaySeconds);
        return data;
    }

    public static double ClampHoverDelay(double seconds) =>
        double.IsFinite(seconds) ? Math.Clamp(seconds, 0, MaxHoverDelaySeconds) : DefaultHoverDelaySeconds;

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}
