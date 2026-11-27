namespace Triangulation.Core;

/// <summary>
/// Coordinates the full "image → subdivision → triangulation" pipeline. The class has no
/// dependency on any UI framework and can run on a background thread.
/// </summary>
public sealed class TriangulationPipeline
{
    private readonly ITriangulator _triangulator;

    public TriangulationPipeline(ITriangulator? triangulator = null)
    {
        _triangulator = triangulator ?? new FarthestPointTriangulator();
    }

    public SubdivisionSnapshot Subdivide(
        PixelImage source,
        TriangulationOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);

        if (options.BrightnessThreshold is < 1 or > 256)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.BrightnessThreshold,
                "The brightness threshold must be between 1 and 256.");
        }

        var fullImage = PixelRect.Full(source);
        var selection = (options.Selection ?? fullImage).Clip(source.Width, source.Height);
        var workingImage = selection == fullImage
            ? source
            : source.CropToCanvas(selection, Rgb24.White);

        var subdivision = ImageSubdivider.Subdivide(
            workingImage,
            options.BrightnessThreshold,
            cancellationToken);

        var vertices = VertexFilter.FilterAndDeduplicate(
            subdivision.Vertices,
            selection,
            workingImage.Width,
            workingImage.Height);

        var subdivisionImage = TriangulationRenderer.RenderMesh(subdivision.Mesh, subdivision.Vertices);
        var pointsImage = TriangulationRenderer.RenderPoints(
            workingImage.Width,
            workingImage.Height,
            vertices);

        return new SubdivisionSnapshot(
            workingImage,
            subdivisionImage,
            pointsImage,
            vertices,
            selection,
            options.BrightnessThreshold);
    }

    public TriangulationResult Triangulate(
        PixelImage source,
        TriangulationOptions options,
        CancellationToken cancellationToken = default)
        => Triangulate(Subdivide(source, options, cancellationToken), cancellationToken);

    /// <summary>Triangulates an existing subdivision snapshot (e.g. with another algorithm).</summary>
    public TriangulationResult Triangulate(
        SubdivisionSnapshot subdivision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(subdivision);

        var mesh = _triangulator.Triangulate(subdivision.Vertices, cancellationToken);
        var triangulatedImage = TriangulationRenderer.RenderEdges(
            subdivision.WorkingImage.Width,
            subdivision.WorkingImage.Height,
            mesh.Vertices,
            mesh.Edges);

        return new TriangulationResult(subdivision, mesh, triangulatedImage);
    }
}
