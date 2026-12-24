namespace Cadence.Checks;

/// <summary>The Mac app's PaletteExtractorTests, one for one.</summary>
public static class PaletteChecks
{
    private static readonly PaletteColor Red = new(1, 0, 0);
    private static readonly PaletteColor Blue = new(0, 0, 1);
    private static readonly PaletteColor Yellow = new(1, 1, 0);

    public static void Run()
    {
        SolidColourFillsOutToThreeShadesOfIt();
        DominantColourComesFirst();
        CoversWithoutVividColoursGetTheFallback();
        VividColourOnABlackCoverIsKept();
        SpecksBelowOnePercentAreIgnored();
        TransparentPixelsAreIgnored();
        AtMostFiveDistinctColours();
        SameInputSameOutput();
        HueSaturationBrightnessRoundTrip();
    }

    /// <summary>A 32 × 32 RGBA image filled by <paramref name="color"/>(x, y).</summary>
    private static byte[] Image(Func<int, int, (byte R, byte G, byte B, byte A)> color)
    {
        var pixels = new byte[32 * 32 * 4];
        for (var y = 0; y < 32; y++)
        {
            for (var x = 0; x < 32; x++)
            {
                var (r, g, b, a) = color(x, y);
                var i = (y * 32 + x) * 4;
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (r, g, b, a);
            }
        }
        return pixels;
    }

    /// <summary>Hue distance around the colour wheel, 0 to 0.5.</summary>
    private static double HueDistance(double a, double b)
    {
        var d = Math.Abs(a - b);
        return Math.Min(d, 1 - d);
    }

    private static void SolidColourFillsOutToThreeShadesOfIt()
    {
        var palette = PaletteExtractor.Palette(Image((_, _) => (255, 0, 0, 255)));
        Check.That(palette.Count == 3, "solid colour: three colours");
        Check.That(palette[0].DistanceTo(Red) < 0.01, "solid colour: itself first");
        Check.That(palette.All(c => HueDistance(c.Hue, 0) < 0.1), "solid colour: all shades of it");
    }

    private static void DominantColourComesFirst()
    {
        // 60% blue, 40% yellow.
        var palette = PaletteExtractor.Palette(Image((x, _) => x < 19 ? ((byte)0, (byte)0, (byte)255, (byte)255) : ((byte)255, (byte)255, (byte)0, (byte)255)));
        Check.That(palette.Count >= 3, "two colours: filled out to three");
        Check.That(palette[0].DistanceTo(Blue) < 0.01, "dominant colour first");
        Check.That(palette[1].DistanceTo(Yellow) < 0.01, "then the next");
    }

    private static void CoversWithoutVividColoursGetTheFallback()
    {
        var covers = new (string Name, byte[] Pixels)[]
        {
            ("black and white", Image((x, y) => (x + y) % 2 == 0 ? ((byte)0, (byte)0, (byte)0, (byte)255) : ((byte)255, (byte)255, (byte)255, (byte)255))),
            ("grey", Image((_, _) => (128, 128, 128, 255))),
            ("near black red", Image((_, _) => (40, 0, 0, 255))),
            ("dull beige", Image((_, _) => (200, 190, 170, 255))),
            ("transparent", Image((_, _) => (255, 0, 0, 0))),
        };
        foreach (var (name, pixels) in covers)
        {
            Check.That(PaletteExtractor.Palette(pixels).SequenceEqual(PaletteExtractor.Fallback), $"fallback for a {name} cover");
        }
    }

    private static void VividColourOnABlackCoverIsKept()
    {
        // Mostly black with an orange band: the black is skipped, the orange wins.
        var palette = PaletteExtractor.Palette(Image((_, y) => y < 6 ? ((byte)255, (byte)128, (byte)0, (byte)255) : ((byte)5, (byte)5, (byte)5, (byte)255)));
        Check.That(palette[0].DistanceTo(new PaletteColor(1, 0.5, 0)) < 0.01, "vivid band on black is kept");
    }

    private static void SpecksBelowOnePercentAreIgnored()
    {
        // 5 green pixels out of 1024.
        var palette = PaletteExtractor.Palette(Image((x, y) => y == 0 && x < 5 ? ((byte)0, (byte)255, (byte)0, (byte)255) : ((byte)255, (byte)0, (byte)0, (byte)255)));
        Check.That(palette.All(c => HueDistance(c.Hue, 1.0 / 3) > 0.2), "specks under 1% ignored");
    }

    private static void TransparentPixelsAreIgnored()
    {
        var palette = PaletteExtractor.Palette(Image((x, _) => x < 16 ? ((byte)0, (byte)255, (byte)0, (byte)0) : ((byte)255, (byte)0, (byte)0, (byte)255)));
        Check.That(palette.All(c => HueDistance(c.Hue, 0) < 0.1), "transparent pixels ignored");
    }

    private static void AtMostFiveDistinctColours()
    {
        // Eight vivid hues in equal stripes.
        var palette = PaletteExtractor.Palette(Image((x, _) =>
        {
            var c = PaletteColor.FromHsb(x / 4 / 8.0, 1, 1);
            return ((byte)(c.Red * 255), (byte)(c.Green * 255), (byte)(c.Blue * 255), (byte)255);
        }));
        Check.That(palette.Count == 5, $"at most five colours (got {palette.Count})");
        for (var i = 0; i < palette.Count; i++)
        {
            for (var j = i + 1; j < palette.Count; j++)
            {
                Check.That(palette[i].DistanceTo(palette[j]) >= PaletteExtractor.MinimumDistance, $"colours {i} and {j} are distinct");
            }
        }
    }

    private static void SameInputSameOutput()
    {
        var pixels = Image((x, y) => ((byte)(x * 8), (byte)(y * 8), (byte)((x + y) * 4), (byte)255));
        Check.That(PaletteExtractor.Palette(pixels).SequenceEqual(PaletteExtractor.Palette(pixels)), "same input, same palette");
    }

    private static void HueSaturationBrightnessRoundTrip()
    {
        foreach (var color in new[] { Red, Blue, Yellow, new PaletteColor(0.2, 0.6, 0.4), new PaletteColor(0.9, 0.3, 0.7) })
        {
            var back = PaletteColor.FromHsb(color.Hue, color.Saturation, color.Brightness);
            Check.That(back.DistanceTo(color) < 1e-9, $"HSB round trip for {color}");
        }
    }
}
