namespace Triangulation.Core;

/// <summary>
/// Selection filtering and near-duplicate removal for subdivision vertices.
/// </summary>
public static class VertexFilter
{
    /// <summary>
    /// Keeps vertices inside <paramref name="selection"/>, applies the legacy border trimming
    /// rules, then removes near-duplicates (Chebyshev distance below two pixels).
    /// </summary>
    public static IReadOnlyList<Vertex> FilterAndDeduplicate(
        IReadOnlyList<Vertex> vertices,
        PixelRect selection,
        int imageWidth,
        int imageHeight)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageHeight);

        var trimTopOrLeft = selection.X != 0 || selection.Y != 0;
        var trimBottomOrRight = selection.Right != imageWidth || selection.Bottom != imageHeight;

        var kept = new List<Vertex>(vertices.Count);
        var buckets = new Dictionary<(int X, int Y), List<Vertex>>();
        foreach (var vertex in vertices)
        {
            if (!selection.Contains(vertex.X, vertex.Y))
            {
                continue;
            }

            if (trimTopOrLeft && (vertex.X == 0 || vertex.Y == 0))
            {
                continue;
            }

            if (trimBottomOrRight && (vertex.X == imageWidth - 1 || vertex.Y == imageHeight - 1))
            {
                continue;
            }

            if (IsNearDuplicate(buckets, vertex))
            {
                continue;
            }

            kept.Add(vertex);
            var bucketKey = (vertex.X / 2, vertex.Y / 2);
            if (!buckets.TryGetValue(bucketKey, out var bucket))
            {
                bucket = [];
                buckets.Add(bucketKey, bucket);
            }

            bucket.Add(vertex);
        }

        return kept;
    }

    private static bool IsNearDuplicate(
        Dictionary<(int X, int Y), List<Vertex>> buckets,
        Vertex candidate)
    {
        var cellX = candidate.X / 2;
        var cellY = candidate.Y / 2;

        for (var offsetX = -1; offsetX <= 1; offsetX++)
        {
            for (var offsetY = -1; offsetY <= 1; offsetY++)
            {
                if (!buckets.TryGetValue((cellX + offsetX, cellY + offsetY), out var bucket))
                {
                    continue;
                }

                foreach (var vertex in bucket)
                {
                    if (Math.Abs(vertex.X - candidate.X) < 2 && Math.Abs(vertex.Y - candidate.Y) < 2)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
