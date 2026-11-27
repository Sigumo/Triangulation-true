namespace Triangulation.Core;

/// <summary>
/// A single 24-bit colour. The original application used <c>System.Drawing.Color</c>;
/// this small value type keeps the core library free of platform drawing APIs.
/// </summary>
public readonly record struct Rgb24(byte R, byte G, byte B)
{
    public static Rgb24 White => new(255, 255, 255);

    public static Rgb24 Black => new(0, 0, 0);

    public static Rgb24 Red => new(255, 0, 0);

    public static Rgb24 Green => new(0, 255, 0);

    public static Rgb24 Blue => new(0, 0, 255);

    /// <summary>
    /// Brightness used by the legacy subdivision code: <c>(11 * B + 30 * R + 59 * G) / 100</c>.
    /// The legacy expression used integer division, so this is an <see cref="int"/> on purpose.
    /// </summary>
    public int Luminance => (11 * B + 30 * R + 59 * G) / 100;
}
