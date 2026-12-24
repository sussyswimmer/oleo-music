namespace Cadence.Checks;

public static class SettingsChecks
{
    public static void Run()
    {
        foreach (var input in new[] { null, "", "   ", "not json", "[1, 2]", "{\"HoverDelaySeconds\": \"slow\"}" })
        {
            var data = SettingsData.Parse(input);
            Check.That(data.PlayerBarEnabled && data.HoverDelaySeconds == SettingsData.DefaultHoverDelaySeconds,
                $"unreadable settings give the defaults: {input ?? "null"}");
        }

        var partial = SettingsData.Parse("{\"ShowClockSeconds\": true, \"SomethingNew\": 3}");
        Check.That(partial.ShowClockSeconds, "a saved value is read");
        Check.That(partial.PlayerBarEnabled && partial.DimArtworkWhenPaused, "missing values keep their defaults");

        Check.That(SettingsData.Parse("{\"HoverDelaySeconds\": 9}").HoverDelaySeconds == SettingsData.MaxHoverDelaySeconds, "hover delay capped");
        Check.That(SettingsData.Parse("{\"HoverDelaySeconds\": -1}").HoverDelaySeconds == 0, "hover delay floored at 0");
        Check.That(SettingsData.ClampHoverDelay(double.NaN) == SettingsData.DefaultHoverDelaySeconds, "NaN hover delay gives the default");

        var changed = new SettingsData { PlayerBarEnabled = false, HoverDelaySeconds = 0.3, ShowTitleWhenCollapsed = false, HideOverFullScreenApps = false };
        var back = SettingsData.Parse(changed.ToJson());
        Check.That(!back.PlayerBarEnabled && back.HoverDelaySeconds == 0.3 && !back.ShowTitleWhenCollapsed && !back.HideOverFullScreenApps,
            "settings survive a save and load");
    }
}
