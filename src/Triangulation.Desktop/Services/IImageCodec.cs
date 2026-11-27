using Triangulation.Core;

namespace Triangulation.Desktop.Services;

public interface IImageCodec
{
    PixelImage LoadNormalized(string path, int width, int height, CancellationToken cancellationToken = default);

    void Save(PixelImage image, string path);
}
