using SkiaSharp;
using Triangulation.Core;

namespace Triangulation.Desktop.Services;

/// <summary>
/// Cross-platform image loading/saving via SkiaSharp, the same native stack Avalonia uses.
/// The longest side is scaled to the requested size and the other side follows the
/// original aspect ratio, so photos are no longer squashed into a square.
/// </summary>
public sealed class SkiaImageCodec : IImageCodec
{
    public PixelImage LoadPreservingAspect(
        string path,
        int maxSide,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxSide);

        using var decoded = SKBitmap.Decode(path)
            ?? throw new InvalidDataException($"Не удалось декодировать изображение \"{path}\".");

        var (width, height) = CalculateTargetSize(decoded.Width, decoded.Height, maxSide);
        using var resized = new SKBitmap(
            new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque));

        using (var canvas = new SKCanvas(resized))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { IsAntialias = true };
            canvas.DrawBitmap(decoded, new SKRect(0, 0, width, height), paint);
        }

        var result = new PixelImage(width, height);
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var x = 0; x < width; x++)
            {
                var color = resized.GetPixel(x, y);
                result[x, y] = new Rgb24(color.Red, color.Green, color.Blue);
            }
        }

        return result;
    }

    internal static (int Width, int Height) CalculateTargetSize(
        int sourceWidth,
        int sourceHeight,
        int maxSide)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxSide);

        if (sourceWidth >= sourceHeight)
        {
            var height = Math.Max(
                1,
                (int)Math.Round((double)sourceHeight * maxSide / sourceWidth, MidpointRounding.AwayFromZero));
            return (maxSide, height);
        }

        var width = Math.Max(
            1,
            (int)Math.Round((double)sourceWidth * maxSide / sourceHeight, MidpointRounding.AwayFromZero));
        return (width, maxSide);
    }

    public void Save(PixelImage image, string path)
    {
        ArgumentNullException.ThrowIfNull(image);

        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (extension == ".bmp")
        {
            SaveBmp(image, path);
            return;
        }

        using var bitmap = new SKBitmap(
            new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Opaque));

        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var color = image[x, y];
                bitmap.SetPixel(x, y, new SKColor(color.R, color.G, color.B));
            }
        }

        using var skImage = SKImage.FromBitmap(bitmap);
        var format = extension switch
        {
            ".jpg" or ".jpeg" => SKEncodedImageFormat.Jpeg,
            _ => SKEncodedImageFormat.Png,
        };

        using var data = skImage.Encode(format, quality: 95)
            ?? throw new IOException("Не удалось закодировать изображение.");

        using var stream = File.Create(path);
        data.SaveTo(stream);
    }

    /// <summary>
    /// Minimal 24-bit BMP writer. SkiaSharp does not ship a BMP encoder, but the legacy
    /// application offered BMP export, so it is implemented here without extra packages.
    /// </summary>
    private static void SaveBmp(PixelImage image, string path)
    {
        var rowStride = ((image.Width * 3) + 3) & ~3;
        var pixelDataSize = rowStride * image.Height;
        var fileSize = 14 + 40 + pixelDataSize;

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);

        // BITMAPFILEHEADER
        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write(fileSize);
        writer.Write(0);          // reserved
        writer.Write(54);         // pixel data offset

        // BITMAPINFOHEADER
        writer.Write(40);
        writer.Write(image.Width);
        writer.Write(image.Height);
        writer.Write((short)1);   // planes
        writer.Write((short)24);  // bits per pixel
        writer.Write(0);          // BI_RGB
        writer.Write(pixelDataSize);
        writer.Write(2_835);      // 72 DPI
        writer.Write(2_835);
        writer.Write(0);          // palette colours
        writer.Write(0);          // important colours

        var row = new byte[rowStride];
        for (var y = image.Height - 1; y >= 0; y--)
        {
            Array.Clear(row);
            for (var x = 0; x < image.Width; x++)
            {
                var color = image[x, y];
                var offset = x * 3;
                row[offset] = color.B;
                row[offset + 1] = color.G;
                row[offset + 2] = color.R;
            }

            writer.Write(row);
        }
    }
}
