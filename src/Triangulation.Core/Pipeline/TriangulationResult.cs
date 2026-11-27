namespace Triangulation.Core;

/// <summary>The complete result of a subdivision + triangulation run.</summary>
public sealed record TriangulationResult(
    SubdivisionSnapshot Subdivision,
    TriangulationMesh Mesh,
    PixelImage TriangulatedImage);
