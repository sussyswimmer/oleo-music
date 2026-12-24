namespace Cadence;

/// <summary>An sRGB colour with components from 0 to 1.</summary>
public readonly record struct PaletteColor(double Red, double Green, double Blue)
{
    /// <summary>From hue, saturation and brightness, each 0 to 1. Hue wraps around.</summary>
    public static PaletteColor FromHsb(double hue, double saturation, double brightness)
    {
        var sector = (hue - Math.Floor(hue)) * 6;
        var chroma = brightness * saturation;
        var x = chroma * (1 - Math.Abs(sector % 2 - 1));
        var (r, g, b) = (int)sector switch
        {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };
        var m = brightness - chroma;
        return new PaletteColor(r + m, g + m, b + m);
    }

    public double Brightness => Math.Max(Red, Math.Max(Green, Blue));

    public double Saturation => Brightness == 0 ? 0 : (Brightness - Math.Min(Red, Math.Min(Green, Blue))) / Brightness;

    public double Hue
    {
        get
        {
            var max = Brightness;
            var delta = max - Math.Min(Red, Math.Min(Green, Blue));
            if (delta <= 0)
            {
                return 0;
            }
            var sector = max == Red ? (Green - Blue) / delta
                : max == Green ? 2 + (Blue - Red) / delta
                : 4 + (Red - Green) / delta;
            var hue = sector / 6;
            return hue < 0 ? hue + 1 : hue;
        }
    }

    public double DistanceTo(PaletteColor other)
    {
        double r = Red - other.Red, g = Green - other.Green, b = Blue - other.Blue;
        return Math.Sqrt(r * r + g * g + b * b);
    }

    /// <summary>The same hue and saturation at <paramref name="factor"/> times the brightness.</summary>
    public PaletteColor ScaledBrightness(double factor) => FromHsb(Hue, Saturation, Math.Min(1, Brightness * factor));
}

/// <summary>Picks the colours for the ambient background from album artwork. Same rules as the Mac app.</summary>
public static class PaletteExtractor
{
    /// <summary>Artwork is downsampled to this many pixels square before sampling.</summary>
    public const int SampleSize = 32;
    public const int MaximumColors = 5;
    public const int MinimumColors = 3;
    /// <summary>Colours covering less than this share of the opaque pixels are noise.</summary>
    public const double MinimumShare = 0.01;
    /// <summary>Colours closer than this (RGB distance, 0 to √3) count as the same colour.</summary>
    public const double MinimumDistance = 0.22;

    /// <summary>For covers with no vivid colours: black and white, greyscale, very dark.</summary>
    public static IReadOnlyList<PaletteColor> Fallback { get; } =
    [
        new(0.20, 0.24, 0.48),
        new(0.42, 0.22, 0.50),
        new(0.12, 0.38, 0.45),
    ];

    /// <summary>Near-black, near-white, grey and dull colours make a muddy background.</summary>
    public static bool IsVibrant(PaletteColor color) => color.Brightness >= 0.2 && color.Saturation >= 0.25;

    /// <summary>
    /// The palette of an image given as RGBA pixels, 8 bits per channel. Returns 3 to 5
    /// distinct colours, the most dominant first, weighted towards vivid ones.
    /// </summary>
    public static IReadOnlyList<PaletteColor> Palette(ReadOnlySpan<byte> rgba)
    {
        var buckets = new Dictionary<int, (int Count, double Red, double Green, double Blue)>();
        var opaquePixels = 0;
        for (var index = 0; index + 3 < rgba.Length; index += 4)
        {
            if (rgba[index + 3] < 128)
            {
                continue;
            }
            opaquePixels++;
            var color = new PaletteColor(rgba[index] / 255.0, rgba[index + 1] / 255.0, rgba[index + 2] / 255.0);
            if (!IsVibrant(color))
            {
                continue;
            }
            var key = BucketKey(color);
            var bucket = buckets.GetValueOrDefault(key);
            buckets[key] = (bucket.Count + 1, bucket.Red + color.Red, bucket.Green + color.Green, bucket.Blue + color.Blue);
        }

        var minimumCount = Math.Max(1, (int)Math.Ceiling(opaquePixels * MinimumShare));
        var ranked = new List<(int Key, PaletteColor Color, double Score)>();
        foreach (var (key, bucket) in buckets)
        {
            if (bucket.Count < minimumCount)
            {
                continue;
            }
            double count = bucket.Count;
            var average = new PaletteColor(bucket.Red / count, bucket.Green / count, bucket.Blue / count);
            ranked.Add((key, average, count * (0.5 + average.Saturation * average.Brightness)));
        }
        // The key breaks ties so the result never depends on dictionary order.
        ranked.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Key.CompareTo(b.Key));

        var chosen = new List<PaletteColor>();
        foreach (var candidate in ranked)
        {
            if (chosen.Count >= MaximumColors)
            {
                break;
            }
            if (chosen.TrueForAll(c => c.DistanceTo(candidate.Color) >= MinimumDistance))
            {
                chosen.Add(candidate.Color);
            }
        }
        if (chosen.Count == 0)
        {
            return Fallback;
        }

        // One or two colours: add darker and slightly shifted shades of them.
        for (var index = 0; chosen.Count < MinimumColors; index++)
        {
            var source = chosen[index % chosen.Count];
            chosen.Add(index % 2 == 0
                ? source.ScaledBrightness(0.55)
                : PaletteColor.FromHsb(source.Hue + 0.06, source.Saturation, source.Brightness * 0.8));
        }
        return chosen;
    }

    /// <summary>Groups similar colours: 24 hues, 4 saturations, 4 brightnesses.</summary>
    private static int BucketKey(PaletteColor color)
    {
        var hue = Math.Min((int)(color.Hue * 24), 23);
        var saturation = Math.Min((int)(color.Saturation * 4), 3);
        var brightness = Math.Min((int)(color.Brightness * 4), 3);
        return hue * 16 + saturation * 4 + brightness;
    }
}
