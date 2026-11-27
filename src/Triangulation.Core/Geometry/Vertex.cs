namespace Triangulation.Core;

/// <summary>A pixel position together with the colour sampled from the source image.</summary>
public readonly record struct Vertex(int X, int Y, Rgb24 Color);
