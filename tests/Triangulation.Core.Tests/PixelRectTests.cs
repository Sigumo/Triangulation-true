using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class PixelRectTests
{
    [Fact]
    public void FromInclusive_ComputesExclusiveSize()
    {
        var rect = PixelRect.FromInclusive(10, 20, 29, 39);

        Assert.Equal(10, rect.X);
        Assert.Equal(20, rect.Y);
        Assert.Equal(20, rect.Width);
        Assert.Equal(20, rect.Height);
        Assert.Equal(30, rect.Right);
        Assert.Equal(40, rect.Bottom);
    }

    [Fact]
    public void Contains_UsesExclusiveRightAndBottomEdges()
    {
        var rect = new PixelRect(1, 2, 3, 4);

        Assert.True(rect.Contains(1, 2));
        Assert.True(rect.Contains(3, 5));
        Assert.False(rect.Contains(4, 2));
        Assert.False(rect.Contains(1, 6));
        Assert.False(rect.Contains(0, 2));
    }

    [Fact]
    public void Clip_TrimsToImageBounds()
    {
        var image = new PixelImage(10, 8);

        Assert.Equal(new PixelRect(0, 0, 10, 8), new PixelRect(-5, -5, 20, 20).Clip(10, 8));
        Assert.Equal(new PixelRect(5, 5, 5, 3), new PixelRect(5, 5, 20, 20).Clip(10, 8));
        Assert.Equal(new PixelRect(10, 8, 0, 0), new PixelRect(20, 20, 5, 5).Clip(10, 8));
        Assert.Equal(PixelRect.Full(image), new PixelRect(0, 0, 10, 8));
    }

    [Fact]
    public void IsEmpty_IsTrueForZeroOrNegativeSize()
    {
        Assert.True(new PixelRect(0, 0, 0, 5).IsEmpty);
        Assert.True(new PixelRect(0, 0, 5, 0).IsEmpty);
        Assert.False(new PixelRect(0, 0, 1, 1).IsEmpty);
    }
}
