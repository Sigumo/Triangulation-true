using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Triangulation.Core;

namespace Triangulation.Desktop.Services;

/// <summary>Converts core <see cref="PixelImage"/> buffers into Avalonia bitmaps for display.</summary>
public static class BitmapConverter
{
    public static Bitmap ToBitmap(PixelImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        var bitmap = new WriteableBitmap(
            new PixelSize(image.Width, image.Height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Opaque);

        using var framebuffer = bitmap.Lock();
        var row = new byte[image.Width * 4];

        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var color = image[x, y];
                var offset = x * 4;
                row[offset] = color.B;
                row[offset + 1] = color.G;
                row[offset + 2] = color.R;
                row[offset + 3] = 255;
            }

            System.Runtime.InteropServices.Marshal.Copy(
                row,
                0,
                IntPtr.Add(framebuffer.Address, y * framebuffer.RowBytes),
                row.Length);
        }

        return bitmap;
    }
}
