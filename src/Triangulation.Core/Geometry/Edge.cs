namespace Triangulation.Core;

/// <summary>An undirected edge between two vertex indices.</summary>
public readonly record struct Edge
{
    public Edge(int first, int second)
    {
        if (first == second)
        {
            throw new ArgumentException("An edge must connect two different vertices.", nameof(second));
        }

        A = Math.Min(first, second);
        B = Math.Max(first, second);
    }

    public int A { get; }

    public int B { get; }
}
