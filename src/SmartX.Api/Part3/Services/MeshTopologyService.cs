using SmartX.Api.Part2.Models;
using SmartX.Api.Part2.Services;
using SmartX.Api.Part3.Algorithms;
using SmartX.Api.Part3.Models;
using SmartX.Api.Services;

namespace SmartX.Api.Part3.Services;

/// <summary>
/// Process-local simulation of radio neighbours; nodes mirror the existing Part 1 registry
/// and Part 2 command engine, keeping their original IDs and health/telemetry values.
/// All graph edits and snapshots are protected by a single short lock.
/// </summary>
public sealed class MeshTopologyService(SensorRegistry registry, SmartXEngine engine)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, MeshLink> _links = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _forcedOffline = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _knownIds = new(StringComparer.OrdinalIgnoreCase);
    private bool _seeded;

    public MeshSnapshot Snapshot()
    {
        lock (_gate)
        {
            var nodes = Sync();
            var links = _links.Values.OrderBy(l => l.Id).ToArray();
            var mst = MeshAlgorithms.Prim(nodes, links);
            var bfs = MeshAlgorithms.Traverse(nodes, links);
            var dfs = MeshAlgorithms.Traverse(nodes, links, method: "dfs");
            var connected = bfs.Order.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var unreachable = nodes.Where(n => !connected.Contains(n.Id) && !n.IsGateway)
                .Select(n => n.Id).ToArray();
            var activeLinks = links.Count(l => nodes.Any(n => n.Id == l.From && n.Online) &&
                                               nodes.Any(n => n.Id == l.To && n.Online));
            return new MeshSnapshot(nodes, links, mst, Math.Round(mst.Sum(x => x.Cost), 2),
                bfs.Visited, unreachable, bfs.Order, dfs.Order, activeLinks,
                nodes.Count(n => n.Online), DateTimeOffset.UtcNow);
        }
    }

    public MeshTraversal Traverse(string method, string start)
    {
        lock (_gate)
        {
            var nodes = Sync();
            return MeshAlgorithms.Traverse(nodes, _links.Values.ToArray(), Resolve(nodes, start), method);
        }
    }

    public MeshRoute Route(string key, string algorithm)
    {
        lock (_gate)
        {
            var nodes = Sync();
            var id = Resolve(nodes, key);
            return MeshAlgorithms.Route(nodes, _links.Values.ToArray(), id, algorithm);
        }
    }

    public bool Contains(string key)
    {
        lock (_gate) return Sync().Any(n => !n.IsGateway &&
            (string.Equals(n.Id, key, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(n.Mac, key, StringComparison.OrdinalIgnoreCase)));
    }

    public (bool Ok, string Error) SetOffline(string key, bool offline)
    {
        lock (_gate)
        {
            var nodes = Sync();
            var id = Resolve(nodes, key);
            if (id == MeshAlgorithms.Gateway || nodes.All(n => n.Id != id))
                return (false, "Sensor was not found or is the gateway.");
            if (offline) _forcedOffline.Add(id);
            else _forcedOffline.Remove(id);
            // Only the *mesh simulation* is forced offline; real device telemetry is
            // not suppressed or modified. The UI identifies this as a simulation.
            return (true, offline ? "Offline simulation applied" : "Offline simulation cleared");
        }
    }

    public (bool Ok, string Error, MeshLink? Edge) Upsert(MeshLinkRequest request)
    {
        lock (_gate)
        {
            var nodes = Sync();
            var a = Resolve(nodes, request.From ?? "");
            var b = Resolve(nodes, request.To ?? "");
            if (!nodes.Any(n => n.Id == a) || !nodes.Any(n => n.Id == b))
                return (false, "Both endpoints must be registered mesh nodes.", null);
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return (false, "A self-link is not allowed.", null);
            if (!double.IsFinite(request.Cost) || request.Cost < 0.1 || request.Cost > 100)
                return (false, "Link weight must be a finite number between 0.1 and 100.", null);
            var id = MeshAlgorithms.LinkId(a, b);
            var edge = new MeshLink(id, a, b, Math.Round(request.Cost, 2));
            _links[id] = edge;
            return (true, "Link saved", edge);
        }
    }

    public bool RemoveLink(string a, string b)
    {
        lock (_gate)
        {
            var nodes = Sync();
            return _links.Remove(MeshAlgorithms.LinkId(Resolve(nodes, a), Resolve(nodes, b)));
        }
    }

    public MeshSnapshot Reset()
    {
        lock (_gate)
        {
            _links.Clear();
            _forcedOffline.Clear();
            _knownIds.Clear();
            _seeded = false;
            return Snapshot(); // Monitor locks are re-entrant on the same thread.
        }
    }

    private static string Resolve(IReadOnlyList<MeshNode> nodes, string key)
        => nodes.FirstOrDefault(n => string.Equals(n.Id, key, StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(n.Mac, key, StringComparison.OrdinalIgnoreCase))?.Id ?? key;

    private MeshNode[] Sync()
    {
        engine.EnsureRegistry(registry);
        var devices = engine.Snapshot().Devices.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        var liveIds = devices.Select(d => d.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        liveIds.Add(MeshAlgorithms.Gateway);
        foreach (var key in _links.Keys.ToArray())
            if (!liveIds.Contains(_links[key].From) || !liveIds.Contains(_links[key].To)) _links.Remove(key);
        _forcedOffline.RemoveWhere(id => !liveIds.Contains(id));
        _knownIds.RemoveWhere(id => !liveIds.Contains(id));

        var list = new List<MeshNode>
        {
            new(MeshAlgorithms.Gateway, "Central IoT gateway", "GATEWAY", "Gateway", "Edge Controller",
                true, false, "Healthy", 500, 65, "Router", null, null, null, true)
        };
        for (var i = 0; i < devices.Length; i++)
        {
            var d = devices[i];
            var angle = 2 * Math.PI * i / Math.Max(6, devices.Length);
            var radius = 245 + (i % 3) * 22;
            var forced = _forcedOffline.Contains(d.Id);
            list.Add(new MeshNode(d.Id, d.Name, d.Mac, d.Category, d.Location,
                d.Online && !forced, forced, forced ? "Simulated offline" : d.Health,
                Math.Round(500 + radius * Math.Cos(angle), 1),
                Math.Round(335 + 218 * Math.Sin(angle), 1),
                d.Metric, d.LastNumber, d.LastBoolean, d.LastSeen));
        }

        if (!_seeded)
        {
            SeedDefaults(devices);
            _seeded = true;
        }
        // Attach only genuinely NEW registrations. A user can intentionally remove
        // every edge of an existing node to demonstrate isolation.
        foreach (var d in devices)
        {
            if (_knownIds.Add(d.Id) && !_links.Values.Any(l => l.From == d.Id || l.To == d.Id))
                AddLink(MeshAlgorithms.Gateway, d.Id, 7);
        }
        return list.ToArray();
    }

    private void AddLink(string a, string b, double cost)
    {
        if (a == b) return;
        var id = MeshAlgorithms.LinkId(a, b);
        _links[id] = new MeshLink(id, a, b, cost);
    }

    private void SeedDefaults(Device[] devices)
    {
        if (devices.Length == 0) return;
        var chosen = devices.Take(12).ToArray();
        // A connected ring with redundant shortcuts: users can disconnect a node and
        // observe re-routing instead of merely showing a decorative star diagram.
        AddLink(MeshAlgorithms.Gateway, chosen[0].Id, 3.2);
        AddLink(MeshAlgorithms.Gateway, chosen[Math.Min(3, chosen.Length - 1)].Id, 5.5);
        for (var i = 0; i + 1 < chosen.Length; i++) AddLink(chosen[i].Id, chosen[i + 1].Id, 2 + (i % 4) * 1.2);
        if (chosen.Length > 2)
        {
            AddLink(chosen[^1].Id, chosen[0].Id, 3.8);
            AddLink(chosen[0].Id, chosen[2].Id, 6);
        }
        if (chosen.Length > 4) AddLink(chosen[2].Id, chosen[4].Id, 2.9);
        if (chosen.Length > 5) AddLink(MeshAlgorithms.Gateway, chosen[^1].Id, 8.5);
        // Beyond the initial demo ring, connect all other registered devices.
        foreach (var d in devices.Skip(chosen.Length)) AddLink(MeshAlgorithms.Gateway, d.Id, 7);
    }
}
