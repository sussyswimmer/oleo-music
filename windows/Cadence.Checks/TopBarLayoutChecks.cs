namespace Cadence.Checks;

public static class TopBarLayoutChecks
{
    public static void Run()
    {
        var chipOnly = TopBarLayout.CollapsedWidth(0, showTitle: true);
        Check.That(chipOnly == TopBarLayout.CollapsedWidth(120, showTitle: false), "no title: the same chip-only pill either way");
        Check.That(chipOnly == 36, $"chip-only pill is 36 wide (got {chipOnly})");

        var withTitle = TopBarLayout.CollapsedWidth(99.2, showTitle: true);
        Check.That(withTitle == chipOnly - 8 + 8 + 100 + 14, $"title width rounds up so the text always fits (got {withTitle})");
        Check.That(TopBarLayout.CollapsedWidth(1000, showTitle: true) == TopBarLayout.CollapsedWidth(TopBarLayout.MaxCollapsedTitleWidth, showTitle: true),
            "long titles are capped");
        Check.That(TopBarLayout.CollapsedWidth(1000, showTitle: true) < TopBarLayout.ExpandedWidth, "collapsed is always narrower than expanded");

        var (left, top) = TopBarLayout.WindowPosition(0, 0, 1920);
        Check.That(left + TopBarLayout.WindowWidth / 2 == 960 && top == 0, "centred on a 1920-wide display");
        (left, top) = TopBarLayout.WindowPosition(-1280, 48, 1280);
        Check.That(left + TopBarLayout.WindowWidth / 2 == -640 && top == 48, "follows a work area that's offset or below a top taskbar");
        (left, _) = TopBarLayout.WindowPosition(0, 0, 1365);
        Check.That(left == Math.Round(left), "whole-pixel position, so the pill stays crisp");

        Check.That(TopBarLayout.ProgressWidth == TopBarLayout.ExpandedWidth - 2 * TopBarLayout.ExpandedPadding, "progress bar spans the player's content");
        Check.That(TopBarLayout.WindowWidth >= TopBarLayout.ExpandedWidth && TopBarLayout.WindowHeight >= TopBarLayout.ExpandedHeight,
            "window fits the expanded player");
    }
}
