namespace Cadence;

/// <summary>
/// The ambient background's picture: nine colour points on a 3 × 3 grid, blended smoothly,
/// the inner ones drifting on slow, unrelated cycles so the pattern doesn't visibly repeat.
/// The colours and motion follow the Mac app's mesh gradient. Drawn small and scaled up.
/// </summary>
public static class AmbientField
{
    /// <summary>Darkens the colours a little so white text stays readable.</summary>
    public const double Darken = 0.28;
    public const double CrossFadeSeconds = 1;
    private const double DriftAmount = 0.12;
    // exp(-distance² × Falloff): neighbouring points (0.5 apart) still blend.
    private const double Falloff = 5.5;

    /// <summary>Nine colours for the grid, with darker corners so the middle glows.</summary>
    public static PaletteColor[] MeshColors(IReadOnlyList<PaletteColor> palette)
    {
        var colors = palette.Count == 0 ? PaletteExtractor.Fallback : palette;
        int[] order = [1, 2, 3, 3, 0, 4, 2, 1, 0];
        var mesh = new PaletteColor[9];
        for (var slot = 0; slot < mesh.Length; slot++)
        {
            var color = colors[order[slot] % colors.Count];
            mesh[slot] = slot is 0 or 2 or 6 or 8 ? color.ScaledBrightness(0.6) : color;
        }
        return mesh;
    }

    /// <summary>The nine points at <paramref name="seconds"/>, in 0–1 coordinates. Corners never move.</summary>
    public static (double X, double Y)[] Points(double seconds)
    {
        double Drift(double period, double phase) => 0.5 + Math.Sin(seconds * 2 * Math.PI / period + phase) * DriftAmount;
        var top = Drift(23, 0);
        var left = Drift(29, 1);
        var centerX = Drift(19, 2);
        var centerY = Drift(31, 3);
        var right = Drift(27, 4);
        var bottom = Drift(25, 5);
        return
        [
            (0, 0), (top, 0), (1, 0),
            (0, left), (centerX, centerY), (1, right),
            (0, 1), (bottom, 1), (1, 1),
        ];
    }

    /// <summary>From one set of mesh colours to another; <paramref name="progress"/> 0 to 1, eased.</summary>
    public static PaletteColor[] Blend(PaletteColor[] from, PaletteColor[] to, double progress)
    {
        var t = Math.Clamp(progress, 0, 1);
        t = t * t * (3 - 2 * t);
        var blended = new PaletteColor[to.Length];
        for (var i = 0; i < to.Length; i++)
        {
            var a = from[i % from.Length];
            var b = to[i];
            // This form lands exactly on both ends.
            blended[i] = new PaletteColor(a.Red * (1 - t) + b.Red * t, a.Green * (1 - t) + b.Green * t, a.Blue * (1 - t) + b.Blue * t);
        }
        return blended;
    }

    /// <summary>Fills <paramref name="pixels"/> (Bgr32, row by row) with the field at <paramref name="seconds"/>.</summary>
    public static void Render(Span<uint> pixels, int width, int height, double seconds, PaletteColor[] colors)
    {
        var points = Points(seconds);
        var keep = 1 - Darken;
        for (var y = 0; y < height; y++)
        {
            var v = (y + 0.5) / height;
            for (var x = 0; x < width; x++)
            {
                var u = (x + 0.5) / width;
                double red = 0, green = 0, blue = 0, total = 0;
                for (var i = 0; i < points.Length; i++)
                {
                    var dx = u - points[i].X;
                    var dy = v - points[i].Y;
                    var weight = Math.Exp(-(dx * dx + dy * dy) * Falloff);
                    red += weight * colors[i].Red;
                    green += weight * colors[i].Green;
                    blue += weight * colors[i].Blue;
                    total += weight;
                }
                var scale = keep / total;
                pixels[y * width + x] = (Channel(red * scale) << 16) | (Channel(green * scale) << 8) | Channel(blue * scale);
            }
        }
    }

    private static uint Channel(double value) => (uint)Math.Clamp((int)Math.Round(value * 255), 0, 255);
}
