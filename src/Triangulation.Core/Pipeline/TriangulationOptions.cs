namespace Triangulation.Core;

/// <summary>Input for a subdivision/triangulation run.</summary>
public sealed record TriangulationOptions
{
    /// <summary>Minimum brightness drop that causes a rectangle to be split.</summary>
    public int BrightnessThreshold { get; init; } = 100;

    /// <summary>
    /// Optional fragment selection in source-image coordinates. When set, pixels outside
    /// the selection are painted white before subdivision and vertices outside it are dropped.
    /// </summary>
    public PixelRect? Selection { get; init; }
}
