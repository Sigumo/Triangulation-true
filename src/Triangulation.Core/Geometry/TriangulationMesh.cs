namespace Triangulation.Core;

/// <summary>The result of a triangulation pass.</summary>
public sealed record TriangulationMesh(
    IReadOnlyList<Vertex> Vertices,
    IReadOnlyList<Edge> Edges,
    IReadOnlyList<TriangleFace> Triangles,
    bool Truncated = false);
