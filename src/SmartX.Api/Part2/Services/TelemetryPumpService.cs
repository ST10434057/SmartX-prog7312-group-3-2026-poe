using Microsoft.AspNetCore.SignalR;
using SmartX.Api.Hubs;
using SmartX.Api.Part3.Services;

using SmartX.Api.Part2.Models;

namespace SmartX.Api.Part2.Services;

public sealed class TelemetryPumpService(
    SmartXEngine engine, MeshHistoryService history, IHubContext<TelemetryHub> hub, ILogger<TelemetryPumpService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var reading = await engine.ProcessNextAsync(token);
                if (reading is not null)
                {
                    history.Add(reading); // Part 3 indexes the original processed Part 2 stream.
                    await hub.Clients.All.SendAsync("telemetryProcessed", new
                    {
                        reading.DeviceId, reading.Severity, reading.QueueLane, reading.Id
                    }, token);
                    // Controlled processing cost makes prioritisation observable during bursts.
                    await Task.Delay(32, token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                log.LogError(ex, "Telemetry consumer failed; restarting loop");
                await Task.Delay(500, token);
            }
        }
    }
}
