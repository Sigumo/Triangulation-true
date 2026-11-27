namespace Triangulation.Core;

/// <summary>Renders subdivision meshes, vertex maps, triangulation edges and colour fills.</summary>
public static class TriangulationRenderer
{
    /// <summary>Draws the subdivided mesh and then colours every vertex pixel.</summary>
    public static PixelImage RenderMesh(PixelImage mesh, IReadOnlyList<Vertex> vertices)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(vertices);

        var image = mesh.Clone();
        foreach (var vertex in vertices)
        {
            if (image.Contains(vertex.X, vertex.Y))
            {
                image[vertex.X, vertex.Y] = vertex.Color;
            }
        }

        return image;
    }

    /// <summary>White canvas with one coloured pixel per vertex.</summary>
    public static PixelImage RenderPoints(int width, int height, IReadOnlyList<Vertex> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);

        var image = PixelImage.CreateFilled(width, height, Rgb24.White);
        foreach (var vertex in vertices)
        {
            if (image.Contains(vertex.X, vertex.Y))
            {
                image[vertex.X, vertex.Y] = vertex.Color;
            }
        }

        return image;
    }

    /// <summary>White canvas with black triangulation edges.</summary>
    public static PixelImage RenderEdges(
        int width,
        int height,
        IReadOnlyList<Vertex> vertices,
        IReadOnlyList<Edge> edges)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(edges);

        var image = PixelImage.CreateFilled(width, height, Rgb24.White);
        foreach (var edge in edges)
        {
            var first = vertices[edge.A];
            var second = vertices[edge.B];
            DrawLine(image, first.X, first.Y, second.X, second.Y, Rgb24.Black);
        }

        return image;
    }

    /// <summary>
    /// Fills every triangle with a smooth barycentric blend of its vertex colours.
    /// </summary>
    /// <remarks>
    /// The legacy WinForms code used GDI+ <c>PathGradientBrush</c> with a triangular blend
    /// shape. Barycentric interpolation is the cross-platform equivalent and yields the same
    /// vertex colours and the same average colour in the middle of a triangle.
    /// </remarks>
    public static PixelImage Paint(
        PixelImage background,
        IReadOnlyList<Vertex> vertices,
        IReadOnlyList<TriangleFace> triangles,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(background);
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(triangles);

        var image = background.Clone();
        foreach (var triangle in triangles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FillTriangle(
                image,
                vertices[triangle.A],
                vertices[triangle.B],
                vertices[triangle.C],
                cancellationToken);
        }

        return image;
    }

    private static void FillTriangle(
        PixelImage image,
        Vertex first,
        Vertex second,
        Vertex third,
        CancellationToken cancellationToken)
    {
        var denominator = ((double)second.Y - third.Y) * (first.X - third.X)
                          + ((double)third.X - second.X) * (first.Y - third.Y);
        if (Math.Abs(denominator) < 1e-12)
        {
            return;
        }

        var minX = Math.Max(0, Math.Min(first.X, Math.Min(second.X, third.X)));
        var maxX = Math.Min(image.Width - 1, Math.Max(first.X, Math.Max(second.X, third.X)));
        var minY = Math.Max(0, Math.Min(first.Y, Math.Min(second.Y, third.Y)));
        var maxY = Math.Min(image.Height - 1, Math.Max(first.Y, Math.Max(second.Y, third.Y)));

        const double epsilon = 1e-9;
        for (var y = minY; y <= maxY; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sampleY = y + 0.5;
            for (var x = minX; x <= maxX; x++)
            {
                var sampleX = x + 0.5;
                var firstWeight = (((second.Y - third.Y) * (sampleX - third.X))
                                   + ((third.X - second.X) * (sampleY - third.Y))) / denominator;
                var secondWeight = (((third.Y - first.Y) * (sampleX - third.X))
                                    + ((first.X - third.X) * (sampleY - third.Y))) / denominator;
                var thirdWeight = 1.0 - firstWeight - secondWeight;

                if (firstWeight < -epsilon || secondWeight < -epsilon || thirdWeight < -epsilon)
                {
                    continue;
                }

                firstWeight = Math.Max(0, firstWeight);
                secondWeight = Math.Max(0, secondWeight);
                thirdWeight = Math.Max(0, thirdWeight);
                var sum = firstWeight + secondWeight + thirdWeight;
                if (sum <= 0)
                {
                    continue;
                }

                image[x, y] = new Rgb24(
                    Blend(first.Color.R, firstWeight, second.Color.R, secondWeight, third.Color.R, thirdWeight, sum),
                    Blend(first.Color.G, firstWeight, second.Color.G, secondWeight, third.Color.G, thirdWeight, sum),
                    Blend(first.Color.B, firstWeight, second.Color.B, secondWeight, third.Color.B, thirdWeight, sum));
            }
        }
    }

    private static byte Blend(
        byte firstColor,
        double firstWeight,
        byte secondColor,
        double secondWeight,
        byte thirdColor,
        double thirdWeight,
        double sum)
    {
        var value = ((firstColor * firstWeight) + (secondColor * secondWeight) + (thirdColor * thirdWeight)) / sum;
        return (byte)Math.Clamp((int)Math.Round(value), 0, 255);
    }

    private static void DrawLine(PixelImage image, int x0, int y0, int x1, int y1, Rgb24 color)
    {
        var dx = Math.Abs(x1 - x0);
        var dy = -Math.Abs(y1 - y0);
        var stepX = x0 < x1 ? 1 : -1;
        var stepY = y0 < y1 ? 1 : -1;
        var error = dx + dy;

        while (true)
        {
            if (image.Contains(x0, y0))
            {
                image[x0, y0] = color;
            }

            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            var doubledError = 2 * error;
            if (doubledError >= dy)
            {
                error += dy;
                x0 += stepX;
            }

            if (doubledError <= dx)
            {
                error += dx;
                y0 += stepY;
            }
        }
    }
}
