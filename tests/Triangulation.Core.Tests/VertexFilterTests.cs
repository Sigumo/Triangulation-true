using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class VertexFilterTests
{
    private static Vertex V(int x, int y) => new(x, y, Rgb24.White);

    [Fact]
    public void NearDuplicates_AreRemovedKeepingFirst()
    {
        var vertices = new[] { V(0, 0), V(1, 1), V(10, 10), V(10, 11), V(200, 200) };

        var result = VertexFilter.FilterAndDeduplicate(
            vertices,
            new PixelRect(0, 0, 256, 256),
            256,
            256);

        Assert.Equal(3, result.Count);
        Assert.Equal(V(0, 0), result[0]);
        Assert.Equal(V(10, 10), result[1]);
        Assert.Equal(V(200, 200), result[2]);
    }

    [Fact]
    public void PointsTwoPixelsApart_AreKept()
    {
        var vertices = new[] { V(10, 10), V(12, 10) };

        var result = VertexFilter.FilterAndDeduplicate(
            vertices,
            new PixelRect(0, 0, 256, 256),
            256,
            256);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void PartialSelection_RemovesOutsidePoints()
    {
        var vertices = new[] { V(5, 5), V(10, 10), V(30, 30) };
        var selection = new PixelRect(8, 8, 10, 10);

        var result = VertexFilter.FilterAndDeduplicate(vertices, selection, 256, 256);

        Assert.Single(result);
        Assert.Equal(V(10, 10), result[0]);
    }

    [Fact]
    public void PartialSelection_TrimsTouchingBorders()
    {
        var vertices = new[] { V(0, 10), V(10, 0), V(255, 10), V(10, 255), V(100, 100) };
        var selection = new PixelRect(0, 0, 128, 128);

        var result = VertexFilter.FilterAndDeduplicate(vertices, selection, 256, 256);

        // x=0 / y=0 stay because the selection starts at the top-left corner, while
        // x=255 / y=255 are outside the selection anyway.
        Assert.Contains(V(0, 10), result);
        Assert.Contains(V(10, 0), result);
        Assert.Contains(V(100, 100), result);
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void SelectionAwayFromEdges_TrimsAllBorders()
    {
        var vertices = new[] { V(0, 10), V(10, 0), V(255, 10), V(10, 255), V(100, 100) };
        var selection = new PixelRect(5, 5, 200, 200);

        var result = VertexFilter.FilterAndDeduplicate(vertices, selection, 256, 256);

        Assert.Single(result);
        Assert.Equal(V(100, 100), result[0]);
    }

    [Fact]
    public void FullSelection_KeepsBorderPoints()
    {
        var vertices = new[] { V(0, 0), V(255, 0), V(0, 255), V(255, 255) };

        var result = VertexFilter.FilterAndDeduplicate(
            vertices,
            new PixelRect(0, 0, 256, 256),
            256,
            256);

        Assert.Equal(4, result.Count);
    }

    [Fact]
    public void NullVertices_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => VertexFilter.FilterAndDeduplicate(null!, new PixelRect(0, 0, 1, 1), 1, 1));
    }
}
