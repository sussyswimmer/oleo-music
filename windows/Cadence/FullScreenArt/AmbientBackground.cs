using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Cadence;

public enum AmbientMotion
{
    /// <summary>Playing: smooth drift.</summary>
    Flowing,
    /// <summary>Paused: the same drift, redrawn rarely.</summary>
    Slow,
    /// <summary>Nothing loaded: no animation at all.</summary>
    Still,
}

/// <summary>
/// The full-screen background: <see cref="AmbientField"/> drawn into a tiny bitmap that the
/// GPU stretches to fill the element (and so the screen). The gradient is smooth anyway, so this looks the same as
/// drawing it full size, for a fraction of the cost. Cross-fades when the palette changes.
/// </summary>
public sealed class AmbientBackground : FrameworkElement
{
    private const int BitmapWidth = 96;
    private static readonly TimeSpan FlowingInterval = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan SlowInterval = TimeSpan.FromMilliseconds(500);

    private readonly DispatcherTimer timer = new(DispatcherPriority.Render);
    private WriteableBitmap? bitmap;
    private uint[] pixels = [];
    private PaletteColor[] fromColors = AmbientField.MeshColors(PaletteExtractor.Fallback);
    private PaletteColor[] toColors = AmbientField.MeshColors(PaletteExtractor.Fallback);
    private double crossFadeStart = double.NegativeInfinity;
    private AmbientMotion motion = AmbientMotion.Still;
    private bool active;

    // Not an Image: an Image with no picture yet lays itself out at 0 × 0, so it would never
    // learn its size and never make the bitmap. A plain element is sized by its container.
    public AmbientBackground()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        timer.Tick += (_, _) => Draw();
        SizeChanged += (_, _) => Resize();
    }

    /// <summary>Whether anyone can see it. When false, nothing is drawn at all.</summary>
    public bool Active
    {
        get => active;
        set
        {
            active = value;
            Draw();
        }
    }

    public AmbientMotion Motion
    {
        get => motion;
        set
        {
            motion = value;
            Draw();
        }
    }

    public void SetPalette(IReadOnlyList<PaletteColor> palette)
    {
        var target = AmbientField.MeshColors(palette);
        if (target.SequenceEqual(toColors))
        {
            return;
        }
        var now = Now;
        fromColors = CurrentColors(now);
        toColors = target;
        crossFadeStart = now;
        Draw();
    }

    private static double Now => Environment.TickCount64 / 1000.0;

    private bool CrossFading(double now) => now - crossFadeStart < AmbientField.CrossFadeSeconds;

    private PaletteColor[] CurrentColors(double now) =>
        CrossFading(now) ? AmbientField.Blend(fromColors, toColors, (now - crossFadeStart) / AmbientField.CrossFadeSeconds) : toColors;

    /// <summary>Matches the bitmap's shape to the screen's, so the blobs aren't stretched.</summary>
    private void Resize()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }
        var height = Math.Clamp((int)Math.Round(BitmapWidth * ActualHeight / ActualWidth), 24, BitmapWidth * 2);
        if (bitmap is not null && bitmap.PixelHeight == height)
        {
            return;
        }
        bitmap = new WriteableBitmap(BitmapWidth, height, 96, 96, PixelFormats.Bgr32, null);
        pixels = new uint[BitmapWidth * height];
        InvalidateVisual();
        Draw();
    }

    /// <summary>Runs on resize only; later frames just rewrite the bitmap's pixels.</summary>
    protected override void OnRender(DrawingContext drawingContext)
    {
        if (bitmap is not null)
        {
            drawingContext.DrawImage(bitmap, new Rect(RenderSize));
        }
    }

    private void Draw()
    {
        if (!active || bitmap is null)
        {
            timer.Stop();
            return;
        }
        var now = Now;
        AmbientField.Render(pixels, bitmap.PixelWidth, bitmap.PixelHeight, now, CurrentColors(now));
        bitmap.WritePixels(new Int32Rect(0, 0, bitmap.PixelWidth, bitmap.PixelHeight), pixels, bitmap.PixelWidth * 4, 0);

        // A cross-fade always runs smoothly, even while paused.
        TimeSpan? next = CrossFading(now) ? FlowingInterval : motion switch
        {
            AmbientMotion.Flowing => FlowingInterval,
            AmbientMotion.Slow => SlowInterval,
            _ => null,
        };
        if (next is { } interval)
        {
            timer.Interval = interval;
            timer.Start();
        }
        else
        {
            timer.Stop();
        }
    }
}
