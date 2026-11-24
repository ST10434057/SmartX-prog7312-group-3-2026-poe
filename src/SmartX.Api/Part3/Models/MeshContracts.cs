using SmartX.Api.Part2.Models;

namespace SmartX.Api.Part3.Models;

// This application is a simulated IoT mesh. Link costs are illustrative,
// dimensionless weights, NOT measured radio power, network latency, or energy.
public sealed record MeshNode(string Id, string Name, string Mac, string Category,
    string Location, bool Online, bool SimulatedOffline, string Health,
    double X, double Y, string Metric, double? LastNumber, bool? LastBoolean,
    DateTimeOffset? LastSeen, bool IsGateway = false);

public sealed record MeshLink(string Id, string From, string To, double Cost);
public sealed record MeshLinkRequest(string From, string To, double Cost);
public sealed record MeshRoute(bool Found, string Algorithm, string Start, string Destination,
    IReadOnlyList<string> NodeIds, IReadOnlyList<string> LinkIds,
    double TotalCost, int Hops, string Explanation);
public sealed record MeshTraversal(string Method, string Start, IReadOnlyList<string> Order, int Visited, int OnlineNodes);
public sealed record MeshSnapshot(IReadOnlyList<MeshNode> Nodes, IReadOnlyList<MeshLink> Links,
    IReadOnlyList<MeshLink> MstLinks, double MstTotalCost, int Reachable,
    IReadOnlyList<string> Unreachable, IReadOnlyList<string> BfsOrder,
    IReadOnlyList<string> DfsOrder, int ActiveLinks, int OnlineNodes,
    DateTimeOffset GeneratedAt, string LinkCostUnit = "illustrative weighted cost");
public sealed record MeshHistoryResult(string NodeId, DateTimeOffset? From, DateTimeOffset? To,
    int IndexCount, int TreeHeight, int TreeNodesVisited,
    IReadOnlyList<TelemetryReading> Readings,
    string DataStructure = "bounded, per-device timestamp AVL tree");
