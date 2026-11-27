using Avalonia.Media.Imaging;
using Triangulation.Core;

namespace Triangulation.Desktop.Services;

/// <summary>Creates display bitmaps from core pixel buffers.</summary>
public interface IBitmapFactory
{
    Bitmap? Create(PixelImage image);
}

public sealed class AvaloniaBitmapFactory : IBitmapFactory
{
    public Bitmap? Create(PixelImage image) => BitmapConverter.ToBitmap(image);
}

public static class BitmapFactoryExtensions
{
    public static Bitmap? CreateIfNotNull(this IBitmapFactory factory, PixelImage? image)
        => image is null ? null : factory.Create(image);
}
