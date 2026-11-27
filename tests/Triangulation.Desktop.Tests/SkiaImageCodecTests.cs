using Triangulation.Core;
using Triangulation.Desktop.Services;

namespace Triangulation.Desktop.Tests;

public sealed class SkiaImageCodecTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        $"triangulation-codec-{Guid.NewGuid():N}");

    private readonly SkiaImageCodec _codec = new();

    public SkiaImageCodecTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void SaveBmp_RoundTripsPixels()
    {
        var source = new PixelImage(8, 6);
        for (var y = 0; y < source.Height; y++)
        {
            for (var x = 0; x < source.Width; x++)
            {
                source[x, y] = new Rgb24((byte)(x * 30), (byte)(y * 40), 128);
            }
        }

        var path = Path.Combine(_directory, "round-trip.bmp");
        _codec.Save(source, path);

        Assert.Equal([0x42, 0x4D], File.ReadAllBytes(path)[..2]);

        var loaded = _codec.LoadPreservingAspect(path, source.Width);
        Assert.Equal(source[0, 0], loaded[0, 0]);
        Assert.Equal(source[7, 5], loaded[7, 5]);
    }

    [Theory]
    [InlineData(32, 18, 16, 9)]
    [InlineData(18, 32, 9, 16)]
    [InlineData(32, 32, 16, 16)]
    public void LoadPreservingAspect_ScalesLongestSide(
        int sourceWidth,
        int sourceHeight,
        int expectedWidth,
        int expectedHeight)
    {
        var source = CreatePattern(sourceWidth, sourceHeight);
        var path = Path.Combine(_directory, $"aspect-{sourceWidth}x{sourceHeight}.png");
        _codec.Save(source, path);

        var loaded = _codec.LoadPreservingAspect(path, maxSide: 16);

        Assert.Equal(expectedWidth, loaded.Width);
        Assert.Equal(expectedHeight, loaded.Height);
    }

    private static PixelImage CreatePattern(int width, int height)
    {
        var image = new PixelImage(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                image[x, y] = new Rgb24((byte)(x * 255 / Math.Max(1, width - 1)), (byte)(y * 255 / Math.Max(1, height - 1)), 64);
            }
        }

        return image;
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
