namespace Cadence;

/// <summary>Sizes and placement of the player bar, in device-independent pixels.</summary>
public static class TopBarLayout
{
    public const double CollapsedHeight = 30;
    public const double ExpandedWidth = 400;
    public const double ExpandedHeight = 172;
    /// <summary>Room around the expanded pill for its shadow. Transparent, so clicks pass through it.</summary>
    public const double ShadowMargin = 24;
    public const double WindowWidth = ExpandedWidth + 2 * ShadowMargin;
    public const double WindowHeight = ExpandedHeight + ShadowMargin;
    public const double MaxCollapsedTitleWidth = 180;
    public const double ExpandedPadding = 20;
    /// <summary>Width of the progress bar in the expanded player.</summary>
    public const double ProgressWidth = ExpandedWidth - 2 * ExpandedPadding;

    private const double ChipInset = 8;
    private const double ChipSize = 20;
    private const double TitleGap = 8;
    private const double TitleEndInset = 14;

    /// <summary>Centred on the work area, flush with its top edge (below the taskbar if that's at the top).</summary>
    public static (double Left, double Top) WindowPosition(double workLeft, double workTop, double workWidth) =>
        (workLeft + Math.Round((workWidth - WindowWidth) / 2), workTop);

    /// <summary>The collapsed pill: the artwork chip alone, or with the title beside it.</summary>
    public static double CollapsedWidth(double titleWidth, bool showTitle) =>
        showTitle && titleWidth > 0
            ? ChipInset + ChipSize + TitleGap + Math.Min(Math.Ceiling(titleWidth), MaxCollapsedTitleWidth) + TitleEndInset
            : ChipInset + ChipSize + ChipInset;
}
