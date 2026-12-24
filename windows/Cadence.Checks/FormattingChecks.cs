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

public static class ClockPatternChecks
{
    public static void Run()
    {
        Check.That(Formatting.ClockPattern("h:mm tt") == "h:mm", "12-hour clock loses AM/PM");
        Check.That(Formatting.ClockPattern("h:mm:ss tt") == "h:mm:ss", "with seconds too");
        Check.That(Formatting.ClockPattern("tt h:mm") == "h:mm", "AM/PM first, as in Korean");
        Check.That(Formatting.ClockPattern("HH:mm") == "HH:mm", "24-hour unchanged");
        Check.That(Formatting.ClockPattern("H.mm") == "H.mm", "other separators unchanged");
        Check.That(Formatting.ClockPattern("HH 'at' mm") == "HH 'at' mm", "quoted text keeps its t");
        Check.That(Formatting.ClockPattern("h:mm t") == "h:mm", "one-letter AM/PM marker too");
    }
}
