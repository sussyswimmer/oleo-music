namespace Cadence.Checks;

public static class AmbientFieldChecks
{
    public static void Run()
    {
        var palette = new[] { new PaletteColor(1, 0, 0), new PaletteColor(0, 1, 0), new PaletteColor(0, 0, 1) };
        var mesh = AmbientField.MeshColors(palette);
        Check.That(mesh.Length == 9, "nine mesh colours");
        Check.That(mesh[4] == palette[0], "the most dominant colour is in the middle");
        Check.That(Math.Abs(mesh[0].Brightness - palette[1].Brightness * 0.6) < 1e-9, "corners are darker");
        Check.That(AmbientField.MeshColors([]).SequenceEqual(AmbientField.MeshColors(PaletteExtractor.Fallback)), "no palette: the fallback");

        foreach (var t in new[] { 0.0, 7.3, 1234.5 })
        {
            var points = AmbientField.Points(t);
            Check.That(points[0] == (0, 0) && points[2] == (1, 0) && points[6] == (0, 1) && points[8] == (1, 1), $"corners fixed at t={t}");
            Check.That(points.All(p => p.X is >= 0 and <= 1 && p.Y is >= 0 and <= 1), $"points stay on screen at t={t}");
            Check.That(Math.Abs(points[4].X - 0.5) <= 0.12 + 1e-9 && Math.Abs(points[4].Y - 0.5) <= 0.12 + 1e-9, $"centre drifts only a little at t={t}");
        }
        Check.That(AmbientField.Points(0)[4] != AmbientField.Points(5)[4], "the centre moves over time");

        var other = AmbientField.MeshColors(PaletteExtractor.Fallback);
        Check.That(AmbientField.Blend(mesh, other, 0).SequenceEqual(mesh), "cross-fade starts at the old colours");
        Check.That(AmbientField.Blend(mesh, other, 1).SequenceEqual(other), "and ends at the new ones");
        Check.That(AmbientField.Blend(mesh, other, 7).SequenceEqual(other), "and stays there");
        var halfway = AmbientField.Blend(mesh, other, 0.5)[4];
        Check.That(Math.Abs(halfway.Red - (mesh[4].Red + other[4].Red) / 2) < 1e-9, "halfway is halfway");

        const int width = 48, height = 27;
        var pixels = new uint[width * height];
        AmbientField.Render(pixels, width, height, 3, AmbientField.MeshColors([new PaletteColor(1, 0.5, 0)]));
        var again = new uint[width * height];
        AmbientField.Render(again, width, height, 3, AmbientField.MeshColors([new PaletteColor(1, 0.5, 0)]));
        Check.That(pixels.SequenceEqual(again), "same time, same picture");
        static double Red(uint pixel) => (pixel >> 16 & 0xFF) / 255.0;
        var centre = Red(pixels[height / 2 * width + width / 2]);
        var corner = Red(pixels[0]);
        Check.That(centre > corner, $"the middle glows brighter than the corners ({centre:0.00} vs {corner:0.00})");
        Check.That(centre <= 1 - AmbientField.Darken + 0.01, $"darkened so white text reads ({centre:0.00})");
        Check.That(pixels.All(p => p >> 24 == 0), "no stray bits in the unused byte");
    }
}
