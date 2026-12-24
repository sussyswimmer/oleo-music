using System.Text;
using System.Text.RegularExpressions;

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

    /// <summary>
    /// A clock pattern without the AM/PM marker, like a phone's lock screen: "h:mm tt" becomes
    /// "h:mm"; 24-hour patterns are unchanged. Quoted literal text is left alone.
    /// </summary>
    public static string ClockPattern(string timePattern)
    {
        var result = new StringBuilder(timePattern.Length);
        char? quote = null;
        for (var i = 0; i < timePattern.Length; i++)
        {
            var c = timePattern[i];
            if (quote is not null)
            {
                result.Append(c);
                if (c == quote)
                {
                    quote = null;
                }
            }
            else if (c is '\'' or '"')
            {
                quote = c;
                result.Append(c);
            }
            else if (c == '\\' && i + 1 < timePattern.Length)
            {
                result.Append(c).Append(timePattern[++i]);
            }
            else if (c != 't')
            {
                result.Append(c);
            }
        }
        return Regex.Replace(result.ToString(), @"\s{2,}", " ").Trim();
    }

    /// <summary>Cuts text to at most <paramref name="maxLength"/> characters, ending with "…" if it was cut.</summary>
    public static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : string.Concat(text.AsSpan(0, Math.Max(0, maxLength - 1)), "…");
}
