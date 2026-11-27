namespace Triangulation.Core;

/// <summary>
/// A mutable, tightly packed 24-bit RGB image buffer. It intentionally has no dependency
/// on <c>System.Drawing</c> or any UI framework so the whole pipeline stays cross-platform
/// and unit-testable.
/// </summary>
public sealed class PixelImage
{
    private readonly Rgb24[] _pixels;

    public PixelImage(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Width = width;
        Height = height;
        _pixels = new Rgb24[checked(width * height)];
    }

    private PixelImage(int width, int height, Rgb24[] pixels)
    {
        Width = width;
        Height = height;
        _pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    public int PixelCount => _pixels.Length;

    /// <summary>All pixels in row-major order. The span is read-only; use the indexer to mutate.</summary>
    public ReadOnlySpan<Rgb24> Pixels => _pixels;

    public Rgb24 this[int x, int y]
    {
        get
        {
            ValidateCoordinates(x, y);
            return _pixels[(y * Width) + x];
        }
        set
        {
            ValidateCoordinates(x, y);
            _pixels[(y * Width) + x] = value;
        }
    }

    public static PixelImage CreateFilled(int width, int height, Rgb24 color)
    {
        var image = new PixelImage(width, height);
        image.Fill(color);
        return image;
    }

    public static PixelImage FromPixels(int width, int height, ReadOnlySpan<Rgb24> pixels)
    {
        var image = new PixelImage(width, height);
        if (pixels.Length != image.PixelCount)
        {
            throw new ArgumentException(
                $"Expected {image.PixelCount} pixels for a {width}x{height} image, got {pixels.Length}.",
                nameof(pixels));
        }

        pixels.CopyTo(image._pixels);
        return image;
    }

    public bool Contains(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

    public void Fill(Rgb24 color) => Array.Fill(_pixels, color);

    public PixelImage Clone() => new(Width, Height, (Rgb24[])_pixels.Clone());

    /// <summary>
    /// Returns a canvas of the same size with pixels outside <paramref name="selection"/>
    /// replaced by <paramref name="background"/>. This is how the legacy "cut fragment"
    /// command worked.
    /// </summary>
    public PixelImage CropToCanvas(PixelRect selection, Rgb24 background)
    {
        var result = CreateFilled(Width, Height, background);
        var clipped = selection.Clip(Width, Height);
        if (clipped.IsEmpty)
        {
            return result;
        }

        for (var y = clipped.Y; y < clipped.Bottom; y++)
        {
            var sourceRow = y * Width;
            var targetRow = result.Width * y;
            Array.Copy(_pixels, sourceRow + clipped.X, result._pixels, targetRow + clipped.X, clipped.Width);
        }

        return result;
    }

    private void ValidateCoordinates(int x, int y)
    {
        if (!Contains(x, y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"Pixel ({x}, {y}) is outside the {Width}x{Height} image.");
        }
    }
}
