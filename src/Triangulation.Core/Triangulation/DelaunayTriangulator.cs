namespace Triangulation.Core;

/// <summary>
/// Bowyer–Watson incremental Delaunay triangulation.
/// </summary>
/// <remarks>
/// Unlike <see cref="FarthestPointTriangulator"/> this is a real Delaunay triangulator:
/// every triangle satisfies the empty-circumcircle property. Points are inserted one by
/// one; all triangles whose circumcircle contains the new point are removed and the
/// resulting cavity is retriangulated. Geometric predicates use exact <see cref="Int128"/>
/// arithmetic, which matters because the subdivision produces many collinear and
/// cocircular points on a pixel grid.
/// </remarks>
public sealed class DelaunayTriangulator : ITriangulator
{
    public TriangulationMesh Triangulate(
        IReadOnlyList<Vertex> vertices,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vertices);

        if (vertices.Count < 3)
        {
            return new TriangulationMesh(vertices, [], []);
        }

        // Duplicate positions would create degenerate triangles; keep the first occurrence.
        var uniqueIndices = new List<int>(vertices.Count);
        var seenPositions = new HashSet<(int X, int Y)>();
        for (var index = 0; index < vertices.Count; index++)
        {
            var vertex = vertices[index];
            if (seenPositions.Add((vertex.X, vertex.Y)))
            {
                uniqueIndices.Add(index);
            }
        }

        if (uniqueIndices.Count < 3)
        {
            return new TriangulationMesh(vertices, [], []);
        }

        var points = new List<Point2>(uniqueIndices.Count + 3);
        foreach (var index in uniqueIndices)
        {
            var vertex = vertices[index];
            points.Add(new Point2(vertex.X, vertex.Y));
        }

        AddSuperTriangle(points, out var superA, out var superB, out var superC);
        var triangles = new List<TempTriangle> { new(superA, superB, superC) };

        for (var pointIndex = 0; pointIndex < uniqueIndices.Count; pointIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            InsertPoint(pointIndex);
        }

        var triangleIndices = new HashSet<(int A, int B, int C)>();
        foreach (var triangle in triangles)
        {
            if (triangle.A >= points.Count - 3
                || triangle.B >= points.Count - 3
                || triangle.C >= points.Count - 3)
            {
                continue;
            }

            var a = uniqueIndices[triangle.A];
            var b = uniqueIndices[triangle.B];
            var c = uniqueIndices[triangle.C];
            var sorted = new[] { a, b, c };
            Array.Sort(sorted);
            triangleIndices.Add((sorted[0], sorted[1], sorted[2]));
        }

        var faces = triangleIndices
            .OrderBy(face => face.A)
            .ThenBy(face => face.B)
            .ThenBy(face => face.C)
            .Select(face => new TriangleFace(face.A, face.B, face.C))
            .ToList();

        var edgeKeys = new HashSet<(int A, int B)>();
        foreach (var face in faces)
        {
            edgeKeys.Add(NormalizeEdge(face.A, face.B));
            edgeKeys.Add(NormalizeEdge(face.B, face.C));
            edgeKeys.Add(NormalizeEdge(face.A, face.C));
        }

        var edges = edgeKeys
            .OrderBy(edge => edge.A)
            .ThenBy(edge => edge.B)
            .Select(edge => new Edge(edge.A, edge.B))
            .ToList();

        return new TriangulationMesh(vertices, edges, faces);

        void InsertPoint(int pointIndex)
        {
            var point = points[pointIndex];
            var badTriangles = new List<int>();

            for (var triangleIndex = 0; triangleIndex < triangles.Count; triangleIndex++)
            {
                if ((triangleIndex & 255) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var triangle = triangles[triangleIndex];
                if (InCircle(
                        points[triangle.A],
                        points[triangle.B],
                        points[triangle.C],
                        point) > 0)
                {
                    badTriangles.Add(triangleIndex);
                }
            }

            if (badTriangles.Count == 0)
            {
                // Should only be possible for a point exactly on a cavity boundary.
                // Fall back to every triangle that contains the point on its boundary.
                for (var triangleIndex = 0; triangleIndex < triangles.Count; triangleIndex++)
                {
                    var triangle = triangles[triangleIndex];
                    if (ContainsPoint(
                            points[triangle.A],
                            points[triangle.B],
                            points[triangle.C],
                            point))
                    {
                        badTriangles.Add(triangleIndex);
                    }
                }

                if (badTriangles.Count == 0)
                {
                    // The super triangle always covers every input point; reaching this
                    // point indicates a broken predicate or invalid coordinates.
                    throw new InvalidOperationException(
                        $"Could not locate a triangle containing point ({point.X}, {point.Y}).");
                }
            }

            var edgeCounts = new Dictionary<(int A, int B), int>();
            foreach (var triangleIndex in badTriangles)
            {
                var triangle = triangles[triangleIndex];
                IncrementEdge(triangle.A, triangle.B);
                IncrementEdge(triangle.B, triangle.C);
                IncrementEdge(triangle.A, triangle.C);
            }

            var badSet = new HashSet<int>(badTriangles);
            var keptTriangles = new List<TempTriangle>(triangles.Count - badTriangles.Count);
            for (var triangleIndex = 0; triangleIndex < triangles.Count; triangleIndex++)
            {
                if (!badSet.Contains(triangleIndex))
                {
                    keptTriangles.Add(triangles[triangleIndex]);
                }
            }

            triangles = keptTriangles;

            foreach (var (edge, count) in edgeCounts)
            {
                if (count != 1)
                {
                    continue;
                }

                var newTriangle = CreateCcwTriangle(pointIndex, edge.A, edge.B);
                if (newTriangle is { } triangle)
                {
                    triangles.Add(triangle);
                }
            }

            void IncrementEdge(int first, int second)
            {
                var edge = NormalizeEdge(first, second);
                edgeCounts[edge] = edgeCounts.TryGetValue(edge, out var count) ? count + 1 : 1;
            }
        }

        TempTriangle? CreateCcwTriangle(int first, int second, int third)
        {
            var cross = Cross(points[first], points[second], points[third]);
            if (cross == 0)
            {
                return null;
            }

            return cross > 0
                ? new TempTriangle(first, second, third)
                : new TempTriangle(first, third, second);
        }
    }

    private static void AddSuperTriangle(
        List<Point2> points,
        out int superA,
        out int superB,
        out int superC)
    {
        var minX = points[0].X;
        var minY = points[0].Y;
        var maxX = minX;
        var maxY = minY;
        foreach (var point in points)
        {
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
        }

        var span = Math.Max(maxX - minX, maxY - minY);
        var margin = (Math.Max(span, 1) * 4) + 16;
        var centerX = minX + ((maxX - minX) / 2);

        superA = points.Count;
        superB = points.Count + 1;
        superC = points.Count + 2;
        points.Add(new Point2(minX - margin, minY - margin));
        points.Add(new Point2(maxX + margin, minY - margin));
        points.Add(new Point2(centerX, maxY + margin));
    }

    private static bool ContainsPoint(Point2 a, Point2 b, Point2 c, Point2 point)
    {
        return Cross(a, b, point) >= 0
               && Cross(b, c, point) >= 0
               && Cross(c, a, point) >= 0;
    }

    /// <summary>
    /// Exact in-circle predicate. Triangles are stored counter-clockwise, so a positive
    /// result means the point lies strictly inside the circumcircle.
    /// </summary>
    private static Int128 InCircle(Point2 a, Point2 b, Point2 c, Point2 point)
    {
        Int128 ax = (Int128)a.X - point.X;
        Int128 ay = (Int128)a.Y - point.Y;
        Int128 bx = (Int128)b.X - point.X;
        Int128 by = (Int128)b.Y - point.Y;
        Int128 cx = (Int128)c.X - point.X;
        Int128 cy = (Int128)c.Y - point.Y;

        var aLength = (ax * ax) + (ay * ay);
        var bLength = (bx * bx) + (by * by);
        var cLength = (cx * cx) + (cy * cy);

        return (aLength * ((bx * cy) - (by * cx)))
               - (bLength * ((ax * cy) - (ay * cx)))
               + (cLength * ((ax * by) - (ay * bx)));
    }

    private static Int128 Cross(Point2 a, Point2 b, Point2 c)
        => (((Int128)b.X - a.X) * ((Int128)c.Y - a.Y))
           - (((Int128)b.Y - a.Y) * ((Int128)c.X - a.X));

    private static (int A, int B) NormalizeEdge(int first, int second)
        => first < second ? (first, second) : (second, first);

    private readonly record struct Point2(int X, int Y);

    private readonly record struct TempTriangle(int A, int B, int C);
}
