using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class PixelImageTests
{
    [Fact]
    public void Indexer_RoundTripsPixels()
    {
        var image = new PixelImage(4, 3);
        var color = new Rgb24(12, 34, 56);

        image[2, 1] = color;

        Assert.Equal(color, image[2, 1]);
        Assert.Equal(12, image.PixelCount);
        Assert.Equal(4, image.Width);
        Assert.Equal(3, image.Height);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(4, 0)]
    [InlineData(0, 3)]
    public void Indexer_RejectsOutOfBoundsCoordinates(int x, int y)
    {
        var image = new PixelImage(4, 3);

        Assert.Throws<ArgumentOutOfRangeException>(() => image[x, y]);
        Assert.Throws<ArgumentOutOfRangeException>(() => image[x, y] = Rgb24.White);
    }

    [Fact]
    public void CreateFilled_FillsEveryPixel()
    {
        var color = new Rgb24(1, 2, 3);
        var image = PixelImage.CreateFilled(3, 2, color);

        Assert.All(image.Pixels.ToArray(), pixel => Assert.Equal(color, pixel));
    }

    [Fact]
    public void Clone_IsIndependent()
    {
        var source = PixelImage.CreateFilled(2, 2, Rgb24.White);
        var clone = source.Clone();

        clone[0, 0] = Rgb24.Black;

        Assert.Equal(Rgb24.White, source[0, 0]);
        Assert.Equal(Rgb24.Black, clone[0, 0]);
    }

    [Fact]
    public void CropToCanvas_WhiteoutsPixelsOutsideSelection()
    {
        var source = new PixelImage(4, 4);
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                source[x, y] = new Rgb24((byte)x, (byte)y, 7);
            }
        }

        var cropped = source.CropToCanvas(new PixelRect(1, 1, 2, 2), Rgb24.White);

        Assert.Equal(4, cropped.Width);
        Assert.Equal(Rgb24.White, cropped[0, 0]);
        Assert.Equal(Rgb24.White, cropped[3, 1]);
        Assert.Equal(source[1, 1], cropped[1, 1]);
        Assert.Equal(source[2, 2], cropped[2, 2]);
        Assert.Equal(Rgb24.White, cropped[3, 3]);
    }

    [Fact]
    public void FromPixels_RejectsWrongLength()
    {
        Assert.Throws<ArgumentException>(() => PixelImage.FromPixels(2, 2, new Rgb24[3]));
    }

    [Fact]
    public void FromPixels_CopiesBuffer()
    {
        var pixels = new[] { Rgb24.White, Rgb24.Black, Rgb24.Red, Rgb24.White };
        var image = PixelImage.FromPixels(2, 2, pixels);

        Assert.Equal(Rgb24.Black, image[1, 0]);
        Assert.Equal(Rgb24.Red, image[0, 1]);
    }
}
