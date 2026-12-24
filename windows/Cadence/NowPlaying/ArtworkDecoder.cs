using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Cadence;

/// <summary>Decodes album art off the UI thread into frozen images that any thread can use.</summary>
public static class ArtworkDecoder
{
    public static BitmapSource? Decode(byte[] bytes)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes, writable: false);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception exception) when (exception is NotSupportedException or FileFormatException or ArgumentException or IOException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            Log.Warn($"Couldn't decode the album art: {exception.Message}");
            return null;
        }
    }

    /// <summary>The image scaled to <paramref name="size"/> × <paramref name="size"/>, as BGRA bytes.</summary>
    public static byte[] SampleBgra(BitmapSource image, int size)
    {
        var scaled = new TransformedBitmap(image, new ScaleTransform(
            (double)size / image.PixelWidth, (double)size / image.PixelHeight));
        var converted = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[size * size * 4];
        converted.CopyPixels(pixels, size * 4, 0);
        return pixels;
    }
}
