namespace Triangulation.Core;

/// <summary>
/// A rectangular region of pixels. Coordinates are pixel corners; <see cref="Width"/>
/// and <see cref="Height"/> are counted in pixels, so the right/bottom edges are exclusive.
/// </summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public static PixelRect Full(PixelImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new PixelRect(0, 0, image.Width, image.Height);
    }

    public static PixelRect FromInclusive(int left, int top, int right, int bottom)
        => new(left, top, right - left + 1, bottom - top + 1);

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;

    public PixelRect Clip(int imageWidth, int imageHeight)
    {
        var left = Math.Clamp(X, 0, imageWidth);
        var top = Math.Clamp(Y, 0, imageHeight);
        var right = Math.Clamp(Right, left, imageWidth);
        var bottom = Math.Clamp(Bottom, top, imageHeight);
        return new PixelRect(left, top, right - left, bottom - top);
    }
}
