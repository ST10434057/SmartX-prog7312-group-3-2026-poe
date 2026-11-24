using SmartX.Api.Part2.Models;
using SmartX.Api.Part3.Algorithms;
using SmartX.Api.Part3.Models;

namespace SmartX.Api.Tests;

public sealed class Part3AlgorithmsTests
{
    private static MeshNode Node(string id, bool online = true)
        => new(id, id, "02:00:00:00:00:01", "Environmental", "Zone A", online,
            !online, online ? "Healthy" : "Simulated offline", 100, 100, "moisture",
            null, null, null, id == "gateway");
    private static MeshLink Edge(string a, string b, double cost)
        => new(MeshAlgorithms.LinkId(a, b), a, b, cost);
    private static readonly MeshNode[] Nodes = [Node("gateway"), Node("a"), Node("b"), Node("c")];
    private static readonly MeshLink[] Links = [
        Edge("gateway", "a", 1), Edge("gateway", "b", 9),
        Edge("a", "b", 1), Edge("b", "c", 2), Edge("a", "c", 10)];

    [Fact]
    public void PrimAndKruskalAgreeOnMinimumTreeCost()
    {
        var prim = MeshAlgorithms.Prim(Nodes, Links);
        var kruskal = MeshAlgorithms.Kruskal(Nodes, Links);
        Assert.Equal(3, prim.Count);
        Assert.Equal(3, kruskal.Count);
        Assert.Equal(4, prim.Sum(e => e.Cost), 4);
        Assert.Equal(prim.Sum(e => e.Cost), kruskal.Sum(e => e.Cost), 4);
    }

    [Fact]
    public void BfsAndDfsVisitEveryLiveNodeExactlyOnce()
    {
        foreach (var mode in new[] { "bfs", "dfs" })
        {
            var result = MeshAlgorithms.Traverse(Nodes, Links, method: mode);
            Assert.Equal(4, result.Visited);
            Assert.Equal(4, result.Order.Distinct().Count());
            Assert.Equal("gateway", result.Order[0]);
        }
    }

    [Fact]
    public void DijkstraFindsMinimumSumOfEdgeWeights()
    {
        var path = MeshAlgorithms.Route(Nodes, Links, "c");
        Assert.True(path.Found);
        Assert.Equal(new[] { "gateway", "a", "b", "c" }, path.NodeIds);
        Assert.Equal(4, path.TotalCost, 4);
        Assert.Equal(3, path.Hops);
    }

    [Fact]
    public void OfflineNodeIsExcludedAndTrafficCanReroute()
    {
        var offline = new[] { Node("gateway"), Node("a", false), Node("b"), Node("c") };
        var path = MeshAlgorithms.Route(offline, Links, "c");
        Assert.True(path.Found);
        Assert.Equal(new[] { "gateway", "b", "c" }, path.NodeIds);
        Assert.Equal(11, path.TotalCost, 4);
        Assert.DoesNotContain("a", MeshAlgorithms.Traverse(offline, Links).Order);
    }

    [Fact]
    public void IsolatedTargetReturnsExplicitNoRoute()
    {
        var path = MeshAlgorithms.Route(Nodes, [Edge("gateway", "a", 1), Edge("b", "c", 2)], "c");
        Assert.False(path.Found);
        Assert.Empty(path.NodeIds);
        Assert.Equal(2, MeshAlgorithms.Traverse(Nodes, [Edge("gateway", "a", 1), Edge("b", "c", 2)]).Visited);
    }

    [Fact]
    public void MstRouteUsesTreeLinksNotUnrelatedEdges()
    {
        var mst = MeshAlgorithms.Prim(Nodes, Links);
        var route = MeshAlgorithms.Route(Nodes, Links, "c", "mst");
        Assert.True(route.Found);
        Assert.All(route.LinkIds, id => Assert.Contains(mst, edge => edge.Id == id));
    }

    private static TelemetryReading Reading(long id, DateTimeOffset at)
        => new(id, "dev-1", at, "float", id * 1.5, null, "%", "Normal", "test", "FIFO");

    [Fact]
    public void AvlSupportsDuplicateTimestampsAndDeduplicatesIds()
    {
        var index = new TimestampAvlIndex();
        var t = DateTimeOffset.UtcNow;
        Assert.True(index.Add(Reading(1, t)));
        Assert.True(index.Add(Reading(2, t)));
        Assert.False(index.Add(Reading(2, t)));
        Assert.Equal(2, index.Count);
        Assert.Equal(new long[] { 2, 1 }, index.Query(null, null).Items.Select(x => x.Id));
    }

    [Fact]
    public void AvlPrunesOldestAndPreservesLogarithmicHeight()
    {
        var index = new TimestampAvlIndex(500);
        var t = DateTimeOffset.UtcNow.AddHours(-10);
        for (var i = 1; i <= 1000; i++) index.Add(Reading(i, t.AddSeconds(i)));
        Assert.Equal(500, index.Count);
        Assert.True(index.Height <= 12, $"Tree is unexpectedly tall: {index.Height}");
        var (items, visits) = index.Query(t.AddSeconds(985), t.AddSeconds(999));
        Assert.Equal(15, items.Count);
        Assert.True(visits < 100, $"Time-window query visited too much of the AVL: {visits}");
        Assert.All(items, r => Assert.InRange(r.Id, 985, 999));
        Assert.DoesNotContain(index.Query(null, null, 500).Items, r => r.Id < 501);
    }

    [Fact]
    public void AvlRejectsReversedRange()
    {
        var index = new TimestampAvlIndex();
        Assert.Throws<ArgumentException>(() => index.Query(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(-1)));
    }
}
