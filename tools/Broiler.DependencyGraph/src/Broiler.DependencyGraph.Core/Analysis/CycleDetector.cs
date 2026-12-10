using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Core.Analysis;

public static class CycleDetector
{
    /// <summary>
    /// Detects all directed cycles (strongly connected components of size > 1, or self-loops)
    /// using Tarjan's Strongly Connected Components algorithm in O(V + E).
    /// </summary>
    public static IReadOnlyList<DependencyCycle> DetectCycles(
        IEnumerable<string> nodeIds,
        IEnumerable<GraphEdge> edges,
        string scope)
    {
        var nodes = nodeIds.Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal).ToList();
        var nodeSet = new HashSet<string>(nodes, StringComparer.Ordinal);

        var adj = new Dictionary<string, List<GraphEdge>>(StringComparer.Ordinal);
        foreach (var n in nodes)
            adj[n] = [];

        foreach (var edge in edges)
        {
            if (nodeSet.Contains(edge.SourceId) && nodeSet.Contains(edge.TargetId))
                adj[edge.SourceId].Add(edge);
        }

        foreach (var list in adj.Values)
            list.Sort((a, b) => string.CompareOrdinal(a.TargetId, b.TargetId));

        int currentIndex = 0;
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowLink = new Dictionary<string, int>(StringComparer.Ordinal);
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var sccs = new List<List<string>>();

        void StrongConnect(string v)
        {
            indices[v] = currentIndex;
            lowLink[v] = currentIndex;
            currentIndex++;
            stack.Push(v);
            onStack.Add(v);

            foreach (var edge in adj[v])
            {
                var w = edge.TargetId;
                if (!indices.ContainsKey(w))
                {
                    StrongConnect(w);
                    lowLink[v] = Math.Min(lowLink[v], lowLink[w]);
                }
                else if (onStack.Contains(w))
                {
                    lowLink[v] = Math.Min(lowLink[v], indices[w]);
                }
            }

            if (lowLink[v] == indices[v])
            {
                var component = new List<string>();
                while (true)
                {
                    var w = stack.Pop();
                    onStack.Remove(w);
                    component.Add(w);
                    if (string.Equals(w, v, StringComparison.Ordinal))
                        break;
                }

                if (component.Count > 1)
                {
                    component.Sort(StringComparer.Ordinal);
                    sccs.Add(component);
                }
                else if (component.Count == 1)
                {
                    var single = component[0];
                    if (adj[single].Any(e => string.Equals(e.TargetId, single, StringComparison.Ordinal)))
                        sccs.Add(component);
                }
            }
        }

        foreach (var v in nodes)
        {
            if (!indices.ContainsKey(v))
                StrongConnect(v);
        }

        sccs.Sort((a, b) => string.CompareOrdinal(a[0], b[0]));

        var cycles = new List<DependencyCycle>(sccs.Count);
        for (int i = 0; i < sccs.Count; i++)
        {
            var compNodes = sccs[i];
            var compSet = new HashSet<string>(compNodes, StringComparer.Ordinal);
            var compEdges = compNodes
                .SelectMany(n => adj[n])
                .Where(e => compSet.Contains(e.TargetId))
                .Select(e => e.Id)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            cycles.Add(new DependencyCycle
            {
                Id = $"cycle:{scope}:{i + 1}",
                Scope = scope,
                NodeIds = compNodes,
                EdgeIds = compEdges
            });
        }

        return cycles;
    }
}
