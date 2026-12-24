using Cadence.Checks;

PositionChecks.Run();
PlaybackStateChecks.Run();
FormattingChecks.Run();
ClockPatternChecks.Run();
SettingsChecks.Run();
TopBarLayoutChecks.Run();
PaletteChecks.Run();
AmbientFieldChecks.Run();

foreach (var failure in Check.Failures)
{
    Console.WriteLine($"FAIL {failure}");
}
Console.WriteLine($"{Check.Passed} passed, {Check.Failures.Count} failed");
return Check.Failures.Count == 0 ? 0 : 1;
