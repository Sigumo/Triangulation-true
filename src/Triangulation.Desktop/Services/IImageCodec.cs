using Triangulation.Core;

namespace Triangulation.Desktop.Services;

public interface IImageCodec
{
    /// <summary>
    /// Loads an image and scales it so its longest side equals <paramref name="maxSide"/>
    /// while preserving the original aspect ratio.
    /// </summary>
    PixelImage LoadPreservingAspect(string path, int maxSide, CancellationToken cancellationToken = default);

    void Save(PixelImage image, string path);
}
