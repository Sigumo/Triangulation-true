using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class TriangulationPipelineTests
{
    [Fact]
    public void FullPipeline_ProducesConsistentImagesAndMesh()
    {
        var source = TestImages.ColoredPattern(64, 64);
        var pipeline = new TriangulationPipeline();

        var result = pipeline.Triangulate(source, new TriangulationOptions { BrightnessThreshold = 8 });

        Assert.Equal(64, result.Subdivision.WorkingImage.Width);
        Assert.Equal(64, result.Subdivision.WorkingImage.Height);
        Assert.Equal(64, result.Subdivision.SubdivisionImage.Width);
        Assert.Equal(64, result.Subdivision.PointsImage.Width);
        Assert.Equal(64, result.TriangulatedImage.Width);
        Assert.Equal(64, result.TriangulatedImage.Height);
        Assert.True(result.Subdivision.Vertices.Count >= 3);
        Assert.NotEmpty(result.Mesh.Edges);
        Assert.NotEmpty(result.Mesh.Triangles);
        Assert.All(result.Mesh.Edges, edge =>
        {
            Assert.InRange(edge.A, 0, result.Mesh.Vertices.Count - 1);
            Assert.InRange(edge.B, 0, result.Mesh.Vertices.Count - 1);
            Assert.NotEqual(edge.A, edge.B);
        });
        Assert.All(result.Mesh.Vertices, vertex =>
        {
            Assert.InRange(vertex.X, 0, 63);
            Assert.InRange(vertex.Y, 0, 63);
            Assert.Equal(source[vertex.X, vertex.Y], vertex.Color);
        });
    }

    [Fact]
    public void PartialSelection_WhiteoutsOutsidePixelsAndFiltersVertices()
    {
        var source = TestImages.ColoredPattern(64, 64);
        var selection = new PixelRect(8, 8, 32, 32);
        var pipeline = new TriangulationPipeline();

        var result = pipeline.Triangulate(
            source,
            new TriangulationOptions { BrightnessThreshold = 8, Selection = selection });

        Assert.Equal(selection, result.Subdivision.Selection);
        Assert.Equal(Rgb24.White, result.Subdivision.WorkingImage[0, 0]);
        Assert.Equal(source[16, 16], result.Subdivision.WorkingImage[16, 16]);
        Assert.All(result.Subdivision.Vertices, vertex => Assert.True(selection.Contains(vertex.X, vertex.Y)));
        Assert.All(result.Mesh.Vertices, vertex => Assert.True(selection.Contains(vertex.X, vertex.Y)));
    }

    [Fact]
    public void Selection_IsClippedToImageBounds()
    {
        var source = TestImages.ColoredPattern(32, 32);
        var pipeline = new TriangulationPipeline();

        var result = pipeline.Subdivide(
            source,
            new TriangulationOptions { BrightnessThreshold = 8, Selection = new PixelRect(16, 16, 100, 100) });

        Assert.Equal(new PixelRect(16, 16, 16, 16), result.Selection);
    }

    [Fact]
    public void NonSquareImage_IsProcessedAtItsOwnDimensions()
    {
        var source = TestImages.ColoredPattern(41, 19);
        var pipeline = new TriangulationPipeline();

        var result = pipeline.Triangulate(source, new TriangulationOptions { BrightnessThreshold = 8 });

        Assert.Equal(41, result.Subdivision.WorkingImage.Width);
        Assert.Equal(19, result.Subdivision.WorkingImage.Height);
        Assert.Equal(41, result.TriangulatedImage.Width);
        Assert.Equal(19, result.TriangulatedImage.Height);
        Assert.All(result.Mesh.Vertices, vertex =>
        {
            Assert.InRange(vertex.X, 0, 40);
            Assert.InRange(vertex.Y, 0, 18);
        });
    }

    [Fact]
    public void Pipeline_IsDeterministic()
    {
        var source = TestImages.ColoredPattern(48, 48);
        var pipeline = new TriangulationPipeline();
        var options = new TriangulationOptions { BrightnessThreshold = 10 };

        var first = pipeline.Triangulate(source, options);
        var second = pipeline.Triangulate(source, options);

        Assert.Equal(first.Subdivision.Vertices, second.Subdivision.Vertices);
        Assert.Equal(first.Mesh.Edges, second.Mesh.Edges);
        Assert.Equal(first.Mesh.Triangles, second.Mesh.Triangles);
    }

    [Fact]
    public void PaintedImage_CanBeProducedFromTriangulation()
    {
        var source = TestImages.ColoredPattern(32, 32);
        var pipeline = new TriangulationPipeline();
        var result = pipeline.Triangulate(source, new TriangulationOptions { BrightnessThreshold = 12 });

        var painted = TriangulationRenderer.Paint(
            result.TriangulatedImage,
            result.Mesh.Vertices,
            result.Mesh.Triangles);

        Assert.Equal(32, painted.Width);
        Assert.Equal(32, painted.Height);
        Assert.NotSame(result.TriangulatedImage, painted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(257)]
    public void InvalidThreshold_Throws(int threshold)
    {
        var pipeline = new TriangulationPipeline();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => pipeline.Subdivide(TestImages.Solid(), new TriangulationOptions { BrightnessThreshold = threshold }));
    }

    [Fact]
    public void EmptySelection_ProducesNoVertices()
    {
        var source = TestImages.ColoredPattern(32, 32);
        var pipeline = new TriangulationPipeline();

        var result = pipeline.Triangulate(
            source,
            new TriangulationOptions { BrightnessThreshold = 8, Selection = new PixelRect(100, 100, 10, 10) });

        Assert.Empty(result.Subdivision.Vertices);
        Assert.Empty(result.Mesh.Triangles);
        Assert.True(result.Subdivision.Selection.IsEmpty);
        Assert.All(result.Subdivision.WorkingImage.Pixels.ToArray(), pixel => Assert.Equal(Rgb24.White, pixel));
    }
}
