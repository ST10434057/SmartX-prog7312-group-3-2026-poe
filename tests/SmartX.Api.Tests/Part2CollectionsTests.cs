using SmartX.Api.Part2.Models;
using SmartX.Api.Part2.Services;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

namespace SmartX.Api.Tests;

public sealed class Part2CollectionsTests
{
    private static SmartXEngine Create() => new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string,string?> { ["SmartX:MaxQueueDepth"]="100" }).Build());

    [Fact]
    public async Task CriticalPacketEntersPriorityQueueAndTimelineRemainsOrdered()
    {
        var e = Create();
        var d = new RegisterDeviceRequest("SX-T1", "Moisture Probe", "02:11:22:33:44:55", "Environmental", "Bay A", "Soil moisture", "%", 20, 100);
        Assert.True(e.Register(d).Ok);
        var t = DateTimeOffset.UtcNow;
        Assert.True(e.Ingest(new IngestTelemetryRequest(d.Id, JsonSerializer.SerializeToElement(50), t)).Ok);
        Assert.True(e.Ingest(new IngestTelemetryRequest(d.Id, JsonSerializer.SerializeToElement(5), t.AddMilliseconds(1))).Ok);
        Assert.Equal(1, e.GetCounters().PriorityDepth);
        var first = await e.ProcessNextAsync(CancellationToken.None);
        Assert.Equal("PRIORITY", first?.QueueLane);
        await e.ProcessNextAsync(CancellationToken.None);
        Assert.Equal(2, e.History(d.Id).Count);
        Assert.True(e.History(d.Id)[0].RecordedAt <= e.History(d.Id)[1].RecordedAt);
    }

    [Fact]
    public async Task OutOfOrderPriorityPacketsCannotOverwriteNewestLiveHealth()
    {
        var engine = Create();
        Assert.True(engine.Register(new RegisterDeviceRequest("moist-1", "Moisture 1",
            "02:01:02:03:04:55", "Environmental", "Farm A / Bay 1", "Soil moisture", "%", 20, 100)).Ok);
        var time = DateTimeOffset.UtcNow.AddSeconds(-2);
        // FIFO arrives first, but an urgent reading is enqueued and processed first.
        Assert.True(engine.Ingest(new IngestTelemetryRequest("moist-1",
            JsonSerializer.SerializeToElement(55), time)).Ok);
        Assert.True(engine.Ingest(new IngestTelemetryRequest("moist-1",
            JsonSerializer.SerializeToElement(8), time.AddMilliseconds(10))).Ok);
        var urgent = await engine.ProcessNextAsync(CancellationToken.None);
        var older = await engine.ProcessNextAsync(CancellationToken.None);
        Assert.Equal("PRIORITY", urgent?.QueueLane);
        Assert.Equal("FIFO", older?.QueueLane);
        Assert.Equal("Critical", engine.Snapshot().Devices.Single().Health);
        Assert.Single(engine.Snapshot().Alerts);
        Assert.Equal(2, engine.History("moist-1").Count);
        Assert.Equal(1, engine.GetCounters().PriorityProcessed);
    }

    [Fact]
    public async Task IncidentJournalTracksOpenResolveAndDuplicateSuppression()
    {
        var engine = Create();
        Assert.True(engine.Register(new RegisterDeviceRequest("node-a", "Node A",
            "02:01:02:03:04:56", "Environmental", "Farm A / Bay 1", "Soil moisture", "%", 20, 100)).Ok);
        Assert.True(engine.Disconnect("node-a"));
        Assert.True(engine.Disconnect("node-a"));
        var state = engine.Snapshot();
        Assert.Single(state.Alerts);
        Assert.Single(state.IncidentJournal);
        Assert.True(state.DuplicateAlertsSuppressed >= 1);
        Assert.Equal("OPENED", state.IncidentJournal[0].Transition);
        Assert.True(engine.SimulateHeartbeat("node-a"));
        state = engine.Snapshot();
        Assert.Empty(state.Alerts);
        Assert.Equal(2, state.IncidentJournal.Count);
        Assert.Equal("RESOLVED", state.IncidentJournal[0].Transition);
        Assert.Equal("OPENED", state.IncidentJournal[1].Transition);
        // A real subsequent sensor reading also updates device state.
        Assert.True(engine.Ingest(new IngestTelemetryRequest("node-a", JsonSerializer.SerializeToElement(65))).Ok);
        await engine.ProcessNextAsync(CancellationToken.None);
        Assert.Equal("Healthy", engine.Snapshot().Devices.Single().Health);
    }

    [Fact]
    public void NonExistentSimulationHeartbeatDoesNotCreateDevice()
    {
        var engine = Create();
        Assert.False(engine.SimulateHeartbeat("missing"));
        Assert.Empty(engine.Snapshot().Devices);
    }

    [Fact]
    public void CommandStackUndoAndDuplicateDisconnectAreConsistent()
    {
        var e = Create();
        Assert.True(e.Register(new RegisterDeviceRequest("SX-PUMP", "Pump A", "02:11:22:33:44:56", "Actuator", "Bay A", "Relay", "state", null, null)).Ok);
        Assert.True(e.SendCommand(new CommandRequest("SX-PUMP", "ON")).Ok);
        Assert.Equal("ON", e.Snapshot().Devices[0].OverrideMode);
        Assert.True(e.UndoLast().Ok);
        Assert.Equal("AUTO", e.Snapshot().Devices[0].OverrideMode);
        Assert.True(e.Disconnect("SX-PUMP"));
        var count = e.Snapshot().Alerts.Count;
        Assert.True(e.Disconnect("SX-PUMP"));
        Assert.Equal(count, e.Snapshot().Alerts.Count);
    }
}
