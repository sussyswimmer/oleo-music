using System.IO;
using System.Windows.Media.Imaging;

namespace Cadence;

/// <summary>Reads the ambient palette out of album art.</summary>
public static class ArtworkPalette
{
    public static IReadOnlyList<PaletteColor> From(BitmapSource? artwork)
    {
        if (artwork is null)
        {
            return PaletteExtractor.Fallback;
        }
        try
        {
            var pixels = ArtworkDecoder.SampleBgra(artwork, PaletteExtractor.SampleSize);
            // BGRA to RGBA.
            for (var i = 0; i + 3 < pixels.Length; i += 4)
            {
                (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
            }
            return PaletteExtractor.Palette(pixels);
        }
        catch (Exception exception) when (exception is NotSupportedException or ArgumentException or InvalidOperationException or IOException or System.Runtime.InteropServices.COMException)
        {
            Log.Warn($"Couldn't read colours from the album art: {exception.Message}");
            return PaletteExtractor.Fallback;
        }
    }
}
