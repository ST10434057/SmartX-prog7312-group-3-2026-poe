using SmartX.Api.Part3.Models;

namespace SmartX.Api.Part3.Algorithms;

/// <summary>
/// Pure graph algorithms. All traversal/routing automatically excludes offline vertices
/// and their incident links. Distinguishes minimum spanning tree from shortest path.
/// </summary>
public static class MeshAlgorithms
{
    public const string Gateway = "gateway";

    public static string LinkId(string a, string b)
        => string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0
            ? $"{a}|{b}" : $"{b}|{a}";

    private static Dictionary<string, List<(string Next, MeshLink Edge)>> Adjacency(
        IReadOnlyList<MeshNode> nodes, IReadOnlyList<MeshLink> links)
    {
        var map = nodes.Where(n => n.Online)
            .ToDictionary(n => n.Id, _ => new List<(string, MeshLink)>(), StringComparer.OrdinalIgnoreCase);
        foreach (var link in links)
        {
            if (!double.IsFinite(link.Cost) || link.Cost <= 0) continue;
            if (!map.ContainsKey(link.From) || !map.ContainsKey(link.To)) continue;
            map[link.From].Add((link.To, link));
            map[link.To].Add((link.From, link));
        }
        foreach (var pair in map)
            pair.Value.Sort((x, y) => string.Compare(x.Item1, y.Item1, StringComparison.OrdinalIgnoreCase));
        return map;
    }

    public static MeshTraversal Traverse(IReadOnlyList<MeshNode> nodes, IReadOnlyList<MeshLink> links,
        string start = Gateway, string method = "bfs")
    {
        var map = Adjacency(nodes, links);
        var dfs = string.Equals(method, "dfs", StringComparison.OrdinalIgnoreCase);
        if (!map.ContainsKey(start)) return new MeshTraversal(dfs ? "DFS" : "BFS", start, [], 0, map.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start };
        var order = new List<string>();
        if (dfs)
        {
            var stack = new Stack<string>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                var next = stack.Pop();
                order.Add(next);
                foreach (var neighbor in map[next].AsEnumerable().Reverse())
                    if (seen.Add(neighbor.Next)) stack.Push(neighbor.Next);
            }
        }
        else
        {
            var queue = new Queue<string>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var next = queue.Dequeue();
                order.Add(next);
                foreach (var neighbor in map[next])
                    if (seen.Add(neighbor.Next)) queue.Enqueue(neighbor.Next);
            }
        }
        return new MeshTraversal(dfs ? "DFS" : "BFS", start, order, order.Count, map.Count);
    }

    /// <summary>Prim's MST of the live component connected to gateway (O(E log V)).</summary>
    public static IReadOnlyList<MeshLink> Prim(IReadOnlyList<MeshNode> nodes, IReadOnlyList<MeshLink> links,
        string start = Gateway)
    {
        var map = Adjacency(nodes, links);
        if (!map.ContainsKey(start)) return [];
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start };
        var frontier = new PriorityQueue<(string To, MeshLink Link), (double Cost, string Id)>();
        void Enqueue(string id)
        {
            foreach (var (next, edge) in map[id])
                if (!visited.Contains(next)) frontier.Enqueue((next, edge), (edge.Cost, edge.Id));
        }
        var tree = new List<MeshLink>(Math.Max(0, map.Count - 1));
        Enqueue(start);
        while (frontier.TryDequeue(out var next, out _))
        {
            if (!visited.Add(next.To)) continue;
            tree.Add(next.Link);
            Enqueue(next.To);
        }
        return tree;
    }

    /// <summary>Independent Kruskal implementation used to cross-check Prim in tests.</summary>
    public static IReadOnlyList<MeshLink> Kruskal(IReadOnlyList<MeshNode> nodes, IReadOnlyList<MeshLink> links)
    {
        var active = nodes.Where(x => x.Online).Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var parents = active.ToDictionary(x => x, x => x, StringComparer.OrdinalIgnoreCase);
        var ranks = active.ToDictionary(x => x, _ => 0, StringComparer.OrdinalIgnoreCase);
        string Root(string id)
        {
            if (!string.Equals(parents[id], id, StringComparison.OrdinalIgnoreCase)) parents[id] = Root(parents[id]);
            return parents[id];
        }
        var selected = new List<MeshLink>();
        foreach (var edge in links.Where(e => active.Contains(e.From) && active.Contains(e.To) &&
                      double.IsFinite(e.Cost) && e.Cost > 0).OrderBy(e => e.Cost).ThenBy(e => e.Id))
        {
            var a = Root(edge.From);
            var b = Root(edge.To);
            if (a == b) continue;
            if (ranks[a] < ranks[b]) (a, b) = (b, a);
            parents[b] = a;
            if (ranks[a] == ranks[b]) ranks[a]++;
            selected.Add(edge);
        }
        return selected;
    }

    public static MeshRoute Route(IReadOnlyList<MeshNode> nodes, IReadOnlyList<MeshLink> links,
        string destination, string algorithm = "shortest", string start = Gateway)
    {
        var mst = string.Equals(algorithm, "mst", StringComparison.OrdinalIgnoreCase);
        var label = mst ? "MST (Prim)" : "Shortest path (Dijkstra)";
        var network = mst ? Prim(nodes, links, start) : links;
        var map = Adjacency(nodes, network);
        if (!map.ContainsKey(start) || !map.ContainsKey(destination))
            return new MeshRoute(false, label, start, destination, [], [], 0, 0,
                "Source or destination is offline or not registered.");
        var distances = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { [start] = 0 };
        var previous = new Dictionary<string, (string Parent, MeshLink Link)>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new PriorityQueue<string, (double Cost, string Id)>();
        queue.Enqueue(start, (0, start));
        while (queue.TryDequeue(out var current, out _))
        {
            if (!visited.Add(current)) continue;
            if (string.Equals(current, destination, StringComparison.OrdinalIgnoreCase)) break;
            foreach (var (neighbor, edge) in map[current])
            {
                var cost = distances[current] + edge.Cost;
                if (distances.TryGetValue(neighbor, out var existing) && cost >= existing - 1e-9) continue;
                distances[neighbor] = cost;
                previous[neighbor] = (current, edge);
                queue.Enqueue(neighbor, (cost, neighbor));
            }
        }
        if (!distances.TryGetValue(destination, out var total))
            return new MeshRoute(false, label, start, destination, [], [], 0, 0,
                "No viable route. The destination is isolated from the gateway.");
        var path = new List<string> { destination };
        var edges = new List<string>();
        var cursor = destination;
        while (!string.Equals(cursor, start, StringComparison.OrdinalIgnoreCase))
        {
            var parent = previous[cursor];
            edges.Add(parent.Link.Id);
            cursor = parent.Parent;
            path.Add(cursor);
        }
        path.Reverse();
        edges.Reverse();
        return new MeshRoute(true, label, start, destination, path, edges, Math.Round(total, 2), edges.Count,
            mst ? "Route follows the minimum TOTAL network-cost spanning tree; it is not necessarily the shortest individual path." :
                  "Dijkstra minimises the SUM of configured link weights for this source-to-destination path.");
    }
}
