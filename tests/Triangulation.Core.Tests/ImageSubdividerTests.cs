using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class ImageSubdividerTests
{
    [Fact]
    public void UniformImage_ReturnsOnlyCorners()
    {
        var source = TestImages.Solid(8, 8);

        var result = ImageSubdivider.Subdivide(source, brightnessThreshold: 10);

        Assert.Equal(4, result.Vertices.Count);
        Assert.Contains(result.Vertices, vertex => vertex is { X: 0, Y: 0 });
        Assert.Contains(result.Vertices, vertex => vertex is { X: 7, Y: 0 });
        Assert.Contains(result.Vertices, vertex => vertex is { X: 0, Y: 7 });
        Assert.Contains(result.Vertices, vertex => vertex is { X: 7, Y: 7 });
        Assert.All(result.Mesh.Pixels.ToArray(), pixel => Assert.Equal(Rgb24.White, pixel));
    }

    [Fact]
    public void ImageWithEdge_DrawsSplitLinesAndCollectsVertices()
    {
        var source = new PixelImage(8, 8);
        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                source[x, y] = x >= 5 ? Rgb24.Black : Rgb24.White;
            }
        }

        var result = ImageSubdivider.Subdivide(source, brightnessThreshold: 10);

        Assert.True(result.Vertices.Count > 4);
        Assert.Contains(result.Mesh.Pixels.ToArray(), pixel => pixel == Rgb24.Black);
        Assert.All(result.Vertices, vertex =>
        {
            Assert.InRange(vertex.X, 0, 7);
            Assert.InRange(vertex.Y, 0, 7);
            Assert.Equal(source[vertex.X, vertex.Y], vertex.Color);
        });
    }

    [Fact]
    public void GradientImage_ProducesVerticesAndMeshLines()
    {
        var source = TestImages.FallingGradient(16, 16);

        var result = ImageSubdivider.Subdivide(source, brightnessThreshold: 5);

        Assert.True(result.Vertices.Count > 4);
        Assert.Contains(result.Mesh.Pixels.ToArray(), pixel => pixel == Rgb24.Black);
        Assert.All(result.Vertices, vertex => Assert.Equal(source[vertex.X, vertex.Y], vertex.Color));
    }

    [Fact]
    public void UniformRectangleExtremes_UseRealCoordinates()
    {
        // The bottom-right quadrant is flat, while the top-right quadrant has an edge.
        // The horizontal split therefore invokes the "extremes" path for the flat
        // rectangle (8, 8, 8, 8). The legacy code emitted (0, 0) there instead.
        var gray = new Rgb24(10, 10, 10);
        var source = PixelImage.CreateFilled(16, 16, gray);
        for (var y = 0; y < 8; y++)
        {
            for (var x = 12; x < 16; x++)
            {
                source[x, y] = Rgb24.White;
            }
        }

        var result = ImageSubdivider.Subdivide(source, brightnessThreshold: 10);

        Assert.Contains(result.Vertices, vertex => vertex is { X: 8, Y: 8 } && vertex.Color == gray);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(257)]
    public void InvalidThreshold_Throws(int threshold)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ImageSubdivider.Subdivide(TestImages.Solid(), threshold));
    }

    [Fact]
    public void Cancellation_IsObserved()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => ImageSubdivider.Subdivide(TestImages.FallingGradient(), 5, cancellation.Token));
    }

    [Fact]
    public void NullSource_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ImageSubdivider.Subdivide(null!, 10));
    }
}
