namespace Triangulation.Core.Tests;

internal static class TestImages
{
    public static PixelImage Solid(int width = 32, int height = 32, byte value = 128)
        => PixelImage.CreateFilled(width, height, new Rgb24(value, value, value));

    /// <summary>Left-to-right gradient from white to black; brightness drops towards the right.</summary>
    public static PixelImage FallingGradient(int width = 32, int height = 32)
    {
        var image = new PixelImage(width, height);
        for (var x = 0; x < width; x++)
        {
            var value = width == 1 ? (byte)0 : (byte)(255 - (x * 255 / (width - 1)));
            for (var y = 0; y < height; y++)
            {
                image[x, y] = new Rgb24(value, value, value);
            }
        }

        return image;
    }

    /// <summary>Diagonal red/green/blue pattern with plenty of contrast in both axes.</summary>
    public static PixelImage ColoredPattern(int width = 32, int height = 32)
    {
        var image = new PixelImage(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                image[x, y] = new Rgb24(
                    (byte)((x * 255) / Math.Max(1, width - 1)),
                    (byte)((y * 255) / Math.Max(1, height - 1)),
                    (byte)(((x + y) * 127) % 256));
            }
        }

        return image;
    }
}
