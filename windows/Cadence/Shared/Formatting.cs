namespace Cadence;

public static class Formatting
{
    /// <summary>"3:07", or "1:02:03" past an hour. Negative or invalid values show as "0:00".</summary>
    public static string PlaybackTime(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0)
        {
            return "0:00";
        }
        var total = (long)seconds;
        var hours = total / 3600;
        var minutes = total % 3600 / 60;
        var secs = total % 60;
        return hours > 0 ? $"{hours}:{minutes:00}:{secs:00}" : $"{minutes}:{secs:00}";
    }

    /// <summary>Cuts text to at most <paramref name="maxLength"/> characters, ending with "…" if it was cut.</summary>
    public static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, Math.Max(0, maxLength - 1)), "…");
}
