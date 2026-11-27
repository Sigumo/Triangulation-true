using Avalonia;

namespace Triangulation.Desktop.Controls;

/// <summary>
/// Shared letterbox geometry for an image displayed with <c>Stretch="Uniform"</c>.
/// The overlay and pointer selection must use exactly the same mapping.
/// </summary>
public static class ImageGeometry
{
    public static Rect GetDisplayedRect(Size viewport, int imageWidth, int imageHeight)
    {
        if (viewport.Width <= 0 || viewport.Height <= 0 || imageWidth <= 0 || imageHeight <= 0)
        {
            return default;
        }

        var scale = Math.Min(viewport.Width / imageWidth, viewport.Height / imageHeight);
        var width = imageWidth * scale;
        var height = imageHeight * scale;
        return new Rect(
            (viewport.Width - width) / 2,
            (viewport.Height - height) / 2,
            width,
            height);
    }

    public static bool TryMapPoint(
        Point point,
        Size viewport,
        int imageWidth,
        int imageHeight,
        bool clampToImage,
        out int x,
        out int y)
    {
        x = 0;
        y = 0;

        var displayed = GetDisplayedRect(viewport, imageWidth, imageHeight);
        if (displayed.Width <= 0 || displayed.Height <= 0)
        {
            return false;
        }

        var scale = displayed.Width / imageWidth;
        var sourceX = (point.X - displayed.X) / scale;
        var sourceY = (point.Y - displayed.Y) / scale;

        if (!clampToImage
            && (sourceX < 0 || sourceX >= imageWidth || sourceY < 0 || sourceY >= imageHeight))
        {
            return false;
        }

        x = Math.Clamp((int)Math.Floor(sourceX), 0, imageWidth - 1);
        y = Math.Clamp((int)Math.Floor(sourceY), 0, imageHeight - 1);
        return true;
    }
}
