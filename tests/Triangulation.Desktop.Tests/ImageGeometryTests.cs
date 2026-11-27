using Avalonia;
using Triangulation.Desktop.Controls;

namespace Triangulation.Desktop.Tests;

public class ImageGeometryTests
{
    [Fact]
    public void WideImage_IsCenteredWithLetterbox()
    {
        var rect = ImageGeometry.GetDisplayedRect(new Size(200, 200), 256, 144);

        Assert.Equal(0, rect.X, precision: 6);
        Assert.Equal(200, rect.Width, precision: 6);
        Assert.Equal(112.5, rect.Height, precision: 6);
        Assert.Equal(43.75, rect.Y, precision: 6);
    }

    [Fact]
    public void PortraitImage_IsCenteredWithPillarbox()
    {
        var rect = ImageGeometry.GetDisplayedRect(new Size(200, 200), 144, 256);

        Assert.Equal(43.75, rect.X, precision: 6);
        Assert.Equal(112.5, rect.Width, precision: 6);
        Assert.Equal(0, rect.Y, precision: 6);
        Assert.Equal(200, rect.Height, precision: 6);
    }

    [Fact]
    public void CenterPoint_MapsToSourceCenter()
    {
        var mapped = ImageGeometry.TryMapPoint(
            new Point(100, 100),
            new Size(200, 200),
            256,
            144,
            clampToImage: false,
            out var x,
            out var y);

        Assert.True(mapped);
        Assert.Equal(128, x);
        Assert.Equal(72, y);
    }

    [Theory]
    [InlineData(100, 20)]
    [InlineData(100, 180)]
    public void LetterboxPoint_IsRejectedWithoutClamping(double x, double y)
    {
        var mapped = ImageGeometry.TryMapPoint(
            new Point(x, y),
            new Size(200, 200),
            256,
            144,
            clampToImage: false,
            out _,
            out _);

        Assert.False(mapped);
    }

    [Theory]
    [InlineData(100, 20, 128, 0)]
    [InlineData(100, 180, 128, 143)]
    [InlineData(0, 100, 0, 72)]
    public void LetterboxPoint_ClampsToImageEdges(double x, double y, int expectedX, int expectedY)
    {
        var mapped = ImageGeometry.TryMapPoint(
            new Point(x, y),
            new Size(200, 200),
            256,
            144,
            clampToImage: true,
            out var sourceX,
            out var sourceY);

        Assert.True(mapped);
        Assert.Equal(expectedX, sourceX);
        Assert.Equal(expectedY, sourceY);
    }

    [Fact]
    public void EmptyImage_ReturnsDefaultRectAndRejectsMapping()
    {
        Assert.Equal(default, ImageGeometry.GetDisplayedRect(new Size(200, 200), 0, 0));
        Assert.False(ImageGeometry.TryMapPoint(
            new Point(10, 10),
            new Size(200, 200),
            0,
            0,
            clampToImage: false,
            out _,
            out _));
    }
}
