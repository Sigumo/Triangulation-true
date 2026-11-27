using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class DelaunayTriangulatorTests
{
    private static Vertex V(int x, int y) => new(x, y, Rgb24.White);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void FewerThanThreeVertices_ProducesEmptyMesh(int count)
    {
        var vertices = Enumerable.Range(0, count).Select(index => V(index * 10, 0)).ToArray();

        var mesh = new DelaunayTriangulator().Triangulate(vertices);

        Assert.Empty(mesh.Edges);
        Assert.Empty(mesh.Triangles);
        Assert.False(mesh.Truncated);
    }

    [Fact]
    public void ThreeVertices_ProduceOneTriangle()
    {
        var vertices = new[] { V(0, 0), V(10, 0), V(0, 10) };

        var mesh = new DelaunayTriangulator().Triangulate(vertices);

        Assert.Single(mesh.Triangles);
        Assert.Equal(3, mesh.Edges.Count);
    }

    [Fact]
    public void Square_ProducesTwoTrianglesAndFiveEdges()
    {
        var vertices = new[] { V(0, 0), V(100, 0), V(0, 100), V(100, 100) };

        var mesh = new DelaunayTriangulator().Triangulate(vertices);

        Assert.Equal(2, mesh.Triangles.Count);
        Assert.Equal(5, mesh.Edges.Count);
    }

    [Fact]
    public void RandomPoints_UseEveryPointAndSatisfyEmptyCircumcircle()
    {
        var random = new Random(20261127);
        var vertices = new List<Vertex>();
        var positions = new HashSet<(int X, int Y)>();
        while (vertices.Count < 60)
        {
            var x = random.Next(0, 256);
            var y = random.Next(0, 256);
            if (positions.Add((x, y)))
            {
                vertices.Add(V(x, y));
            }
        }

        var mesh = new DelaunayTriangulator().Triangulate(vertices);
        var used = new HashSet<int>();
        foreach (var triangle in mesh.Triangles)
        {
            used.Add(triangle.A);
            used.Add(triangle.B);
            used.Add(triangle.C);
            AssertTriangleIsNonDegenerate(mesh, triangle);
            foreach (var vertex in vertices)
            {
                if (vertex == vertices[triangle.A]
                    || vertex == vertices[triangle.B]
                    || vertex == vertices[triangle.C])
                {
                    continue;
                }

                Assert.False(IsStrictlyInsideCircumcircle(
                    vertices[triangle.A],
                    vertices[triangle.B],
                    vertices[triangle.C],
                    vertex));
            }
        }

        Assert.Equal(vertices.Count, used.Count);
        Assert.NotEmpty(mesh.Edges);
    }

    [Fact]
    public void Grid_HasPlanarTriangulationCounts()
    {
        var vertices = CreateGrid(5);

        var mesh = new DelaunayTriangulator().Triangulate(vertices);
        var used = mesh.Triangles.SelectMany(t => new[] { t.A, t.B, t.C }).ToHashSet();

        Assert.Equal(25, used.Count);
        // n = 25, hull = 16: triangles = 2n - 2 - h = 32, edges = 3n - 3 - h = 56.
        Assert.Equal(32, mesh.Triangles.Count);
        Assert.Equal(56, mesh.Edges.Count);
    }

    [Fact]
    public void SixBySixGrid_HasPlanarTriangulationCounts()
    {
        var vertices = CreateGrid(6);

        var mesh = new DelaunayTriangulator().Triangulate(vertices);

        // n = 36, hull = 20: triangles = 50, edges = 85.
        Assert.Equal(50, mesh.Triangles.Count);
        Assert.Equal(85, mesh.Edges.Count);
    }

    private static List<Vertex> CreateGrid(int size)
    {
        var vertices = new List<Vertex>(size * size);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                vertices.Add(V(28 + (x * 40), 28 + (y * 40)));
            }
        }

        return vertices;
    }

    [Fact]
    public void CollinearPoints_DoNotProduceTriangles()
    {
        var vertices = new[] { V(0, 0), V(10, 0), V(20, 0), V(30, 0) };

        var mesh = new DelaunayTriangulator().Triangulate(vertices);

        Assert.Empty(mesh.Triangles);
        Assert.Empty(mesh.Edges);
    }

    [Fact]
    public void DuplicatePositions_AreIgnored()
    {
        var vertices = new[] { V(0, 0), V(100, 0), V(0, 100), V(0, 0), V(100, 0) };

        var mesh = new DelaunayTriangulator().Triangulate(vertices);

        Assert.Single(mesh.Triangles);
        Assert.Equal(3, mesh.Edges.Count);
    }

    [Fact]
    public void Triangulation_IsDeterministic()
    {
        var random = new Random(42);
        var vertices = Enumerable.Range(0, 100)
            .Select(_ => V(random.Next(0, 256), random.Next(0, 256)))
            .ToArray();
        var triangulator = new DelaunayTriangulator();

        var first = triangulator.Triangulate(vertices);
        var second = triangulator.Triangulate(vertices);

        Assert.Equal(first.Edges, second.Edges);
        Assert.Equal(first.Triangles, second.Triangles);
    }

    [Fact]
    public void Cancellation_IsObserved()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var vertices = Enumerable.Range(0, 20).Select(index => V(index * 7, index * 11)).ToArray();

        Assert.Throws<OperationCanceledException>(
            () => new DelaunayTriangulator().Triangulate(vertices, cancellation.Token));
    }

    [Fact]
    public void NullVertices_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new DelaunayTriangulator().Triangulate(null!));
    }

    [Fact]
    public void Pipeline_CanReuseSubdivisionForAnotherTriangulator()
    {
        var source = TestImages.ColoredPattern(32, 32);
        var subdivision = new TriangulationPipeline().Subdivide(
            source,
            new TriangulationOptions { BrightnessThreshold = 12 });
        var pipeline = new TriangulationPipeline(new DelaunayTriangulator());

        var result = pipeline.Triangulate(subdivision);

        Assert.Same(subdivision, result.Subdivision);
        Assert.NotEmpty(result.Mesh.Triangles);
        Assert.Equal(subdivision.WorkingImage.Width, result.TriangulatedImage.Width);
    }

    private static void AssertTriangleIsNonDegenerate(TriangulationMesh mesh, TriangleFace triangle)
    {
        var a = mesh.Vertices[triangle.A];
        var b = mesh.Vertices[triangle.B];
        var c = mesh.Vertices[triangle.C];
        var cross = ((long)b.X - a.X) * ((long)c.Y - a.Y)
                    - ((long)b.Y - a.Y) * ((long)c.X - a.X);
        Assert.True(cross != 0);

        // TriangleFace stores indices sorted for deterministic output, so orientation is
        // not part of the public contract. The empty-circle check below handles either sign.
    }

    private static bool IsStrictlyInsideCircumcircle(Vertex a, Vertex b, Vertex c, Vertex point)
    {
        var ax = (double)a.X - point.X;
        var ay = (double)a.Y - point.Y;
        var bx = (double)b.X - point.X;
        var by = (double)b.Y - point.Y;
        var cx = (double)c.X - point.X;
        var cy = (double)c.Y - point.Y;

        var determinant = ((ax * ax) + (ay * ay)) * ((bx * cy) - (by * cx))
                          - ((bx * bx) + (by * by)) * ((ax * cy) - (ay * cx))
                          + ((cx * cx) + (cy * cy)) * ((ax * by) - (ay * bx));

        var orientation = ((double)b.X - a.X) * ((double)c.Y - a.Y)
                          - ((double)b.Y - a.Y) * ((double)c.X - a.X);
        if (orientation < 0)
        {
            determinant = -determinant;
        }

        return determinant > 1e-7;
    }
}
