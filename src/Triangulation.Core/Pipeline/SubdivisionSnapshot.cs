namespace Triangulation.Core;

/// <summary>The intermediate state produced by image subdivision.</summary>
public sealed record SubdivisionSnapshot(
    PixelImage WorkingImage,
    PixelImage SubdivisionImage,
    PixelImage PointsImage,
    IReadOnlyList<Vertex> Vertices,
    PixelRect Selection,
    int BrightnessThreshold);
