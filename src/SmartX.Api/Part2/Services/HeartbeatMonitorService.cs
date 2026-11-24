using SmartX.Api.Part2.Models;

namespace SmartX.Api.Part2.Services;

/// <summary>
/// Independently sweeps stale heartbeats. Disconnection detection still works
/// when the mock ESP32 simulator is switched off.
/// </summary>
public sealed class HeartbeatMonitorService(SmartXEngine engine, ILogger<HeartbeatMonitorService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(token)) engine.CheckDisconnects();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            logger.LogInformation("Heartbeat monitor stopped");
        }
    }
}
