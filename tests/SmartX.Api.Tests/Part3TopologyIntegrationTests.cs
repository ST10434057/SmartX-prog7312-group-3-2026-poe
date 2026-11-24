using Microsoft.Extensions.Configuration;
using SmartX.Api.Models;
using SmartX.Api.Services;
using SmartX.Api.Part2.Services;
using SmartX.Api.Part3.Services;

namespace SmartX.Api.Tests;

public sealed class Part3TopologyIntegrationTests
{
    private static (SensorRegistry Registry, SmartXEngine Engine, MeshTopologyService Topology) Setup()
    {
        var registry = new SensorRegistry();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var engine = new SmartXEngine(config);
        return (registry, engine, new MeshTopologyService(registry, engine));
    }

    [Fact]
    public void MeshReusesOriginalRegisteredGuidAndMac()
    {
        var (registry, engine, topology) = Setup();
        Assert.True(registry.TryRegister(new SensorRegistrationRequest("02:42:00:00:00:11", "Moisture A",
            "Greenhouse A", SensorCategory.Environmental), out var registered, out _));
        var state = topology.Snapshot();
        var node = Assert.Single(state.Nodes.Where(x => !x.IsGateway));
        Assert.Equal(registered!.Id.ToString(), node.Id);
        Assert.Equal(registered.UniqueIdentifier, node.Mac);
        Assert.True(engine.TryGetDevice(node.Id, out _));
        Assert.True(topology.Route(node.Mac, "shortest").Found);
    }

    [Fact]
    public void ForcedFailureCanBeRestoredWithoutChangingRegistry()
    {
        var (registry, _, topology) = Setup();
        registry.TryRegister(new SensorRegistrationRequest("02:42:00:00:00:12", "Pump A",
            "Bay 1", SensorCategory.Actuator), out var registered, out _);
        var id = registered!.Id.ToString();
        Assert.True(topology.SetOffline(id, true).Ok);
        Assert.False(topology.Route(id, "shortest").Found);
        Assert.True(topology.Snapshot().Nodes.Single(n => n.Id == id).SimulatedOffline);
        Assert.True(topology.SetOffline(id, false).Ok);
        Assert.True(topology.Route(id, "shortest").Found);
        Assert.NotNull(registry.Get(registered.Id));
    }

    [Fact]
    public void RemovingAllLinksTrulyIsolatesKnownSensorAndResetRestoresLinks()
    {
        var (registry, _, topology) = Setup();
        registry.TryRegister(new SensorRegistrationRequest("02:42:00:00:00:13", "Sensor One",
            "Zone 1", SensorCategory.Environmental), out var first, out _);
        registry.TryRegister(new SensorRegistrationRequest("02:42:00:00:00:14", "Sensor Two",
            "Zone 2", SensorCategory.Environmental), out _, out _);
        var id = first!.Id.ToString();
        var state = topology.Snapshot();
        Assert.True(topology.Route(id, "shortest").Found);
        foreach (var edge in state.Links.Where(x => x.From == id || x.To == id))
            Assert.True(topology.RemoveLink(edge.From, edge.To));
        Assert.False(topology.Route(id, "shortest").Found);
        Assert.True(topology.Snapshot().Unreachable.Contains(id));
        topology.Reset();
        Assert.True(topology.Route(id, "shortest").Found);
    }

    [Fact]
    public void NewRegistrationsAreDiscoveredOnNextTopologyRefresh()
    {
        var (registry, _, topology) = Setup();
        topology.Snapshot();
        registry.TryRegister(new SensorRegistrationRequest("02:42:00:00:00:15", "Later sensor",
            "Zone 3", SensorCategory.PowerConsumption), out var registered, out _);
        var refreshed = topology.Snapshot();
        Assert.Contains(refreshed.Nodes, node => node.Id == registered!.Id.ToString());
        Assert.True(topology.Route(registered!.Id.ToString(), "shortest").Found);
    }
}
