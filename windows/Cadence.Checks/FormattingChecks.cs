namespace Cadence.Checks;

public static class FormattingChecks
{
    public static void Run()
    {
        Check.That(Formatting.PlaybackTime(0) == "0:00", "zero");
        Check.That(Formatting.PlaybackTime(-5) == "0:00", "negative");
        Check.That(Formatting.PlaybackTime(double.NaN) == "0:00", "NaN");
        Check.That(Formatting.PlaybackTime(double.PositiveInfinity) == "0:00", "infinity");
        Check.That(Formatting.PlaybackTime(7.9) == "0:07", "rounds down");
        Check.That(Formatting.PlaybackTime(187) == "3:07", "minutes and seconds");
        Check.That(Formatting.PlaybackTime(3723) == "1:02:03", "past an hour");

        Check.That(Formatting.Truncate("short", 10) == "short", "short text unchanged");
        Check.That(Formatting.Truncate("exactly10!", 10) == "exactly10!", "text at the limit unchanged");
        Check.That(Formatting.Truncate("much longer text", 10) == "much long…", "long text cut with an ellipsis");
        Check.That(Formatting.Truncate("much longer text", 10).Length == 10, "cut text fits the limit");
    }
}
