namespace Triangulation.Core;

/// <summary>A triangle that references three vertex indices.</summary>
public readonly record struct TriangleFace(int A, int B, int C);
