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

        var loaded = _codec.LoadNormalized(path, source.Width, source.Height);
        Assert.Equal(source[0, 0], loaded[0, 0]);
        Assert.Equal(source[7, 5], loaded[7, 5]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
