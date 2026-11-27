namespace Triangulation.Core;

/// <summary>Builds a triangulation from a set of coloured vertices.</summary>
public interface ITriangulator
{
    TriangulationMesh Triangulate(
        IReadOnlyList<Vertex> vertices,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Port of the original "farthest point" triangulation heuristic.
/// </summary>
/// <remarks>
/// The legacy application labelled this Delaunay triangulation. It is not a Delaunay
/// triangulator: it starts from the two right-most vertices and repeatedly connects the
/// vertex with the largest angle opposite the current edge. The heuristic is preserved
/// here to keep migrated results comparable. Replace this class (or add a real
/// Bowyer–Watson implementation behind <see cref="ITriangulator"/>) if true Delaunay
/// output is required.
/// </remarks>
public sealed class FarthestPointTriangulator : ITriangulator
{
    public TriangulationMesh Triangulate(
        IReadOnlyList<Vertex> vertices,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vertices);

        if (vertices.Count < 3)
        {
            return new TriangulationMesh(vertices, [], [], Truncated: false);
        }

        var count = vertices.Count;
        var adjacency = new HashSet<int>[count];
        for (var i = 0; i < count; i++)
        {
            adjacency[i] = [];
        }

        var edges = new List<Edge>(count * 2);
        var edgeKeys = new HashSet<(int A, int B)>();
        var queue = new Queue<(int First, int Second, int Direction)>();

        var (firstIndex, secondIndex) = FindTwoRightmostVertices(vertices);
        AddEdge(firstIndex, secondIndex);
        queue.Enqueue((firstIndex, secondIndex, 0));

        // A hard safety cap: malformed meshes must not hang the UI thread forever.
        var maxSteps = Math.Max(1_024L, (long)count * count * 8);
        long steps = 0;
        var truncated = false;

        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (++steps > maxSteps)
            {
                truncated = true;
                break;
            }

            var (first, second, direction) = queue.Dequeue();
            Expand(first, second, direction);
        }

        var triangles = BuildTriangles(adjacency);
        return new TriangulationMesh(vertices, edges, triangles, truncated);

        void AddEdge(int a, int b)
        {
            if (a == b)
            {
                return;
            }

            var edge = new Edge(a, b);
            if (edgeKeys.Add((edge.A, edge.B)))
            {
                edges.Add(edge);
            }

            adjacency[a].Add(b);
            adjacency[b].Add(a);
        }

        void Expand(int firstIndex, int secondIndex, int direction)
        {
            AddEdge(firstIndex, secondIndex);

            var first = vertices[firstIndex];
            var second = vertices[secondIndex];
            var baseSquared = DistanceSquared(first, second);
            var found = false;
            var minimumCosine = 2.0;
            var selected = -1;

            for (var candidate = 0; candidate < count; candidate++)
            {
                if (candidate == firstIndex || candidate == secondIndex)
                {
                    continue;
                }

                var third = vertices[candidate];
                if (direction != 0 && GetVertexDirection(first, second, third) == direction)
                {
                    continue;
                }

                // Preserved legacy short-circuit: any shared neighbour closes the current
                // branch, even if it is not the candidate that would be selected.
                if (adjacency[firstIndex].Contains(candidate) && adjacency[secondIndex].Contains(candidate))
                {
                    return;
                }

                var firstSquared = DistanceSquared(first, third);
                var secondSquared = DistanceSquared(third, second);
                var denominator = 2.0 * Math.Sqrt(firstSquared * secondSquared);
                if (denominator <= 0)
                {
                    continue;
                }

                var cosine = (-baseSquared + firstSquared + secondSquared) / denominator;
                if (!(cosine < minimumCosine))
                {
                    continue;
                }

                minimumCosine = cosine;
                selected = candidate;
                found = true;
            }

            if (!found)
            {
                return;
            }

            AddEdge(firstIndex, selected);
            AddEdge(secondIndex, selected);

            var childDirection = -GetVertexDirection(first, second, vertices[selected]);
            queue.Enqueue((firstIndex, selected, childDirection));
            queue.Enqueue((selected, secondIndex, childDirection));
        }
    }

    internal static (int First, int Second) FindTwoRightmostVertices(IReadOnlyList<Vertex> vertices)
    {
        var first = 0;
        var second = 1;

        if (vertices[first].X < vertices[second].X)
        {
            (first, second) = (second, first);
        }

        for (var index = 2; index < vertices.Count; index++)
        {
            if (vertices[index].X > vertices[first].X)
            {
                second = first;
                first = index;
            }
            else if (vertices[index].X > vertices[second].X)
            {
                second = index;
            }
        }

        return (first, second);
    }

    /// <summary>
    /// Twice the signed area of the triangle; the sign identifies the side of
    /// <paramref name="second"/> relative to the directed line <paramref name="first"/>–<paramref name="third"/>.
    /// </summary>
    internal static int GetVertexDirection(Vertex first, Vertex second, Vertex third)
    {
        var turn = ((long)third.X - first.X) * ((long)second.Y - first.Y)
                   - ((long)third.Y - first.Y) * ((long)second.X - first.X);
        return Math.Sign(turn);
    }

    internal static double DistanceSquared(Vertex first, Vertex second)
    {
        var dx = (double)first.X - second.X;
        var dy = (double)first.Y - second.Y;
        return (dx * dx) + (dy * dy);
    }

    private static List<TriangleFace> BuildTriangles(HashSet<int>[] adjacency)
    {
        // Sorted neighbour lists keep the output deterministic while avoiding an
        // O(n^3) scan over the whole vertex set.
        var neighbours = new int[adjacency.Length][];
        for (var index = 0; index < adjacency.Length; index++)
        {
            neighbours[index] = adjacency[index].Order().ToArray();
        }

        var triangles = new List<TriangleFace>();
        for (var first = 0; first < neighbours.Length; first++)
        {
            var firstNeighbours = neighbours[first];
            foreach (var second in firstNeighbours)
            {
                if (second <= first)
                {
                    continue;
                }

                foreach (var third in firstNeighbours)
                {
                    if (third <= second)
                    {
                        continue;
                    }

                    if (adjacency[second].Contains(third))
                    {
                        triangles.Add(new TriangleFace(first, second, third));
                    }
                }
            }
        }

        return triangles;
    }
}
