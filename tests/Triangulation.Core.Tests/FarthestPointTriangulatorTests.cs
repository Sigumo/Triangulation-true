using Triangulation.Core;

namespace Triangulation.Core.Tests;

public class FarthestPointTriangulatorTests
{
    private static Vertex V(int x, int y) => new(x, y, Rgb24.White);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void FewerThanThreeVertices_ProducesEmptyMesh(int count)
    {
        var vertices = Enumerable.Range(0, count).Select(index => V(index * 10, 0)).ToArray();

        var mesh = new FarthestPointTriangulator().Triangulate(vertices);

        Assert.Empty(mesh.Edges);
        Assert.Empty(mesh.Triangles);
        Assert.False(mesh.Truncated);
    }

    [Fact]
    public void ThreeVertices_ProduceOneTriangleAndThreeEdges()
    {
        var vertices = new[] { V(0, 0), V(10, 0), V(0, 10) };

        var mesh = new FarthestPointTriangulator().Triangulate(vertices);

        Assert.Single(mesh.Triangles);
        Assert.Equal(3, mesh.Edges.Count);
        Assert.Equal(new TriangleFace(0, 1, 2), mesh.Triangles[0]);
        Assert.All(mesh.Edges, edge => Assert.InRange(edge.A, 0, 2));
    }

    [Fact]
    public void Square_ProducesTwoTrianglesAndFiveEdges()
    {
        var vertices = new[] { V(0, 0), V(255, 0), V(0, 255), V(255, 255) };

        var mesh = new FarthestPointTriangulator().Triangulate(vertices);

        Assert.Equal(2, mesh.Triangles.Count);
        Assert.Equal(5, mesh.Edges.Count);
        Assert.Contains(new TriangleFace(0, 1, 3), mesh.Triangles);
        Assert.Contains(new TriangleFace(0, 2, 3), mesh.Triangles);
    }

    [Fact]
    public void EveryTriangleEdgeExistsInTheEdgeList()
    {
        var vertices = TestImages.ColoredPattern(64, 64);
        var snapshot = new TriangulationPipeline().Subdivide(
            vertices,
            new TriangulationOptions { BrightnessThreshold = 8 });

        var mesh = new FarthestPointTriangulator().Triangulate(snapshot.Vertices);
        var edgeSet = mesh.Edges.Select(edge => (edge.A, edge.B)).ToHashSet();

        Assert.NotEmpty(mesh.Triangles);
        foreach (var triangle in mesh.Triangles)
        {
            Assert.Contains((Math.Min(triangle.A, triangle.B), Math.Max(triangle.A, triangle.B)), edgeSet);
            Assert.Contains((Math.Min(triangle.B, triangle.C), Math.Max(triangle.B, triangle.C)), edgeSet);
            Assert.Contains((Math.Min(triangle.A, triangle.C), Math.Max(triangle.A, triangle.C)), edgeSet);
            Assert.True(triangle.A < triangle.B && triangle.B < triangle.C);
        }
    }

    [Fact]
    public void Triangulation_IsDeterministic()
    {
        var vertices = TestImages.ColoredPattern(48, 48);
        var snapshot = new TriangulationPipeline().Subdivide(
            vertices,
            new TriangulationOptions { BrightnessThreshold = 6 });
        var triangulator = new FarthestPointTriangulator();

        var first = triangulator.Triangulate(snapshot.Vertices);
        var second = triangulator.Triangulate(snapshot.Vertices);

        Assert.Equal(first.Edges, second.Edges);
        Assert.Equal(first.Triangles, second.Triangles);
    }

    [Fact]
    public void LegacyGrid_CanExceedPlanarTriangulationLimits()
    {
        // Documents the known non-Delaunay behaviour of the historical heuristic:
        // for 36 grid points the planar maximum is 85 edges / 50 triangles, but the
        // heuristic creates overlapping cliques and exceeds both limits.
        var vertices = new List<Vertex>();
        for (var y = 0; y < 6; y++)
        {
            for (var x = 0; x < 6; x++)
            {
                vertices.Add(V(28 + (x * 40), 28 + (y * 40)));
            }
        }

        var mesh = new FarthestPointTriangulator().Triangulate(vertices);

        Assert.True(
            mesh.Edges.Count > 85 || mesh.Triangles.Count > 50,
            $"Expected legacy output to exceed planar limits, got {mesh.Edges.Count} edges / {mesh.Triangles.Count} triangles.");
    }

    [Fact]
    public void CollinearVertices_DoNotCrash()
    {
        var vertices = new[] { V(0, 0), V(10, 0), V(20, 0), V(30, 0) };

        var mesh = new FarthestPointTriangulator().Triangulate(vertices);

        Assert.NotNull(mesh);
        Assert.All(mesh.Edges, edge => Assert.NotEqual(edge.A, edge.B));
    }

    [Fact]
    public void Cancellation_IsObserved()
    {
        var vertices = TestImages.ColoredPattern(32, 32);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => new FarthestPointTriangulator().Triangulate(
                Enumerable.Range(0, 50).Select(index => V(index, index * 3)).ToArray(),
                cancellation.Token));
    }

    [Fact]
    public void NullVertices_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new FarthestPointTriangulator().Triangulate(null!));
    }
}
