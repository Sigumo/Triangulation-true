using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class TriangulationRendererTests
{
    private static Vertex V(int x, int y, Rgb24 color) => new(x, y, color);

    [Fact]
    public void RenderPoints_DrawsColouredVerticesOnWhite()
    {
        var vertices = new[] { V(1, 1, Rgb24.Red), V(5, 5, Rgb24.Black) };

        var image = TriangulationRenderer.RenderPoints(8, 8, vertices);

        Assert.Equal(Rgb24.Red, image[1, 1]);
        Assert.Equal(Rgb24.Black, image[5, 5]);
        Assert.Equal(Rgb24.White, image[0, 0]);
    }

    [Fact]
    public void RenderEdges_DrawsBlackLine()
    {
        var vertices = new[] { V(1, 1, Rgb24.White), V(6, 6, Rgb24.White) };

        var image = TriangulationRenderer.RenderEdges(8, 8, vertices, [new Edge(0, 1)]);

        Assert.Equal(Rgb24.Black, image[1, 1]);
        Assert.Equal(Rgb24.Black, image[3, 3]);
        Assert.Equal(Rgb24.Black, image[6, 6]);
        Assert.Equal(Rgb24.White, image[0, 7]);
    }

    [Fact]
    public void RenderMesh_PreservesMeshAndColoursVertices()
    {
        var mesh = PixelImage.CreateFilled(4, 4, Rgb24.White);
        mesh[2, 2] = Rgb24.Black;
        var vertices = new[] { V(1, 1, Rgb24.Red) };

        var image = TriangulationRenderer.RenderMesh(mesh, vertices);

        Assert.Equal(Rgb24.Black, image[2, 2]);
        Assert.Equal(Rgb24.Red, image[1, 1]);
        Assert.Equal(Rgb24.White, mesh[1, 1]);
    }

    [Fact]
    public void Paint_UsesBarycentricVertexColours()
    {
        var background = PixelImage.CreateFilled(16, 16, Rgb24.White);
        var vertices = new[]
        {
            V(0, 0, new Rgb24(255, 0, 0)),
            V(10, 0, new Rgb24(0, 255, 0)),
            V(0, 10, new Rgb24(0, 0, 255)),
        };

        var image = TriangulationRenderer.Paint(background, vertices, [new TriangleFace(0, 1, 2)]);

        // At (2.5, 2.5) the weights are 0.5 / 0.25 / 0.25.
        Assert.Equal(new Rgb24(128, 64, 64), image[2, 2]);
        Assert.Equal(Rgb24.White, image[15, 15]);
        Assert.Equal(Rgb24.White, background[2, 2]);
    }

    [Fact]
    public void Paint_SolidTriangle_FillsWholeTriangle()
    {
        var background = PixelImage.CreateFilled(16, 16, Rgb24.White);
        var color = new Rgb24(12, 34, 56);
        var vertices = new[] { V(0, 0, color), V(12, 0, color), V(0, 12, color) };

        var image = TriangulationRenderer.Paint(background, vertices, [new TriangleFace(0, 1, 2)]);

        Assert.Equal(color, image[3, 3]);
        Assert.Equal(color, image[1, 1]);
        Assert.Equal(Rgb24.White, image[12, 12]);
    }

    [Fact]
    public void Paint_DegenerateTriangle_IsIgnored()
    {
        var background = PixelImage.CreateFilled(8, 8, Rgb24.White);
        var vertices = new[] { V(0, 0, Rgb24.Red), V(4, 0, Rgb24.Green), V(8, 0, Rgb24.Blue) };

        var image = TriangulationRenderer.Paint(background, vertices, [new TriangleFace(0, 1, 2)]);

        Assert.All(image.Pixels.ToArray(), pixel => Assert.Equal(Rgb24.White, pixel));
    }

    [Fact]
    public void Paint_Cancellation_IsObserved()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var background = PixelImage.CreateFilled(16, 16, Rgb24.White);
        var vertices = new[] { V(0, 0, Rgb24.Red), V(10, 0, Rgb24.Green), V(0, 10, Rgb24.Blue) };

        Assert.Throws<OperationCanceledException>(
            () => TriangulationRenderer.Paint(
                background,
                vertices,
                [new TriangleFace(0, 1, 2)],
                cancellation.Token));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => TriangulationRenderer.RenderPoints(4, 4, null!));
        Assert.Throws<ArgumentNullException>(() => TriangulationRenderer.Paint(null!, [], []));
    }
}
