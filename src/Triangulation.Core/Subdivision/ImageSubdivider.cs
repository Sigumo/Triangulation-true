namespace Triangulation.Core;

/// <summary>Raw output of the brightness-driven quadtree subdivision.</summary>
public sealed record SubdivisionResult(PixelImage Mesh, IReadOnlyList<Vertex> Vertices);

/// <summary>
/// Port of the legacy recursive image subdivision. A rectangle is split in half while its
/// brightness range exceeds the threshold; split lines are painted black into the mesh image
/// and representative vertices are collected for the triangulation pass.
/// </summary>
public static class ImageSubdivider
{
    public static SubdivisionResult Subdivide(
        PixelImage source,
        int brightnessThreshold,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (brightnessThreshold is < 1 or > 256)
        {
            throw new ArgumentOutOfRangeException(
                nameof(brightnessThreshold),
                brightnessThreshold,
                "The brightness threshold must be between 1 and 256.");
        }

        var mesh = PixelImage.CreateFilled(source.Width, source.Height, Rgb24.White);
        var vertices = new List<Vertex>(capacity: 256);
        var context = new SubdivisionContext(source, mesh, vertices, brightnessThreshold, cancellationToken);

        context.Split(new PixelRect(0, 0, source.Width, source.Height), vertical: true);
        context.AddCornerVertices();

        return new SubdivisionResult(mesh, vertices);
    }

    private sealed class SubdivisionContext(
        PixelImage source,
        PixelImage mesh,
        List<Vertex> vertices,
        int brightnessThreshold,
        CancellationToken cancellationToken)
    {
        public void Split(PixelRect rect, bool vertical)
        {
            if (rect.IsEmpty)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (vertical)
            {
                SplitVertically(rect);
            }
            else
            {
                SplitHorizontally(rect);
            }
        }

        public void AddCornerVertices()
        {
            AddVertex(0, 0);
            AddVertex(source.Width - 1, 0);
            AddVertex(0, source.Height - 1);
            AddVertex(source.Width - 1, source.Height - 1);
        }

        private void SplitVertically(PixelRect rect)
        {
            if (rect.Width < 2)
            {
                return;
            }

            var half = rect.Width / 2;
            var left = new PixelRect(rect.X, rect.Y, half, rect.Height);
            var right = new PixelRect(rect.X + half, rect.Y, rect.Width - half, rect.Height);

            if (HasContrast(left))
            {
                DrawVerticalLine(rect.X + half, rect.Y, rect.Height, half);
                Split(left, vertical: false);
            }

            // The legacy code checked the right half only after processing the left one.
            if (!HasContrast(right))
            {
                return;
            }

            DrawVerticalLine(rect.X + half, rect.Y, rect.Height, half);
            Split(right, vertical: false);
        }

        private void SplitHorizontally(PixelRect rect)
        {
            if (rect.Height < 2)
            {
                return;
            }

            var half = rect.Height / 2;
            var top = new PixelRect(rect.X, rect.Y, rect.Width, half);
            var bottom = new PixelRect(rect.X, rect.Y + half, rect.Width, rect.Height - half);

            if (HasContrast(top))
            {
                DrawHorizontalLine(rect.X, rect.Y + half, rect.Width, half);
                Split(top, vertical: true);
            }
            else
            {
                AddBrightnessExtremes(top);
            }

            if (!HasContrast(bottom))
            {
                AddBrightnessExtremes(bottom);
                return;
            }

            DrawHorizontalLine(rect.X, rect.Y + half, rect.Width, half);
            MarkRed(rect.X, rect.Y + half);
            Split(bottom, vertical: true);
        }

        private bool HasContrast(PixelRect rect)
        {
            if (rect.IsEmpty)
            {
                return false;
            }

            var runningMaximum = source[rect.X, rect.Y].Luminance;
            for (var x = rect.X; x < rect.Right; x++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (var y = rect.Y; y < rect.Bottom; y++)
                {
                    var luminance = source[x, y].Luminance;
                    if (runningMaximum - luminance >= brightnessThreshold)
                    {
                        return true;
                    }

                    if (luminance > runningMaximum)
                    {
                        runningMaximum = luminance;
                    }
                }
            }

            return false;
        }

        private void AddBrightnessExtremes(PixelRect rect)
        {
            if (rect.IsEmpty)
            {
                return;
            }

            var minX = rect.X;
            var minY = rect.Y;
            var maxX = rect.X;
            var maxY = rect.Y;
            var minimum = source[minX, minY].Luminance;
            var maximum = minimum;

            for (var x = rect.X; x < rect.Right; x++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (var y = rect.Y; y < rect.Bottom; y++)
                {
                    var luminance = source[x, y].Luminance;
                    if (luminance < minimum)
                    {
                        minimum = luminance;
                        minX = x;
                        minY = y;
                    }

                    if (luminance > maximum)
                    {
                        maximum = luminance;
                        maxX = x;
                        maxY = y;
                    }
                }
            }

            // The legacy implementation initialised both points to (0, 0) and therefore
            // emitted a bogus (0, 0) vertex for every uniform rectangle. Fixed here.
            AddVertex(minX, minY);
            AddVertex(maxX, maxY);
        }

        private void DrawVerticalLine(int x, int y, int height, int halfWidth)
        {
            for (var offset = 0; offset < height; offset++)
            {
                mesh[x, y + offset] = Rgb24.Black;
                if (IsTiny(height) && IsTiny(halfWidth))
                {
                    AddVertex(x, y + offset);
                }
            }
        }

        private void DrawHorizontalLine(int x, int y, int width, int halfHeight)
        {
            for (var offset = 0; offset < width; offset++)
            {
                mesh[x + offset, y] = Rgb24.Black;
                if (IsTiny(width) && IsTiny(halfHeight))
                {
                    AddVertex(x + offset, y);
                }
            }
        }

        private void MarkRed(int x, int y)
        {
            mesh[x, y] = Rgb24.Red;
            AddVertex(x, y);
        }

        private void AddVertex(int x, int y) => vertices.Add(new Vertex(x, y, source[x, y]));

        private static bool IsTiny(int value) => value is 1 or 2;
    }
}
