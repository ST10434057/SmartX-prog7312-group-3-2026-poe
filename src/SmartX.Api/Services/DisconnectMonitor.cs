using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using SmartX.Api.Hubs;
using SmartX.Api.Options;

namespace SmartX.Api.Services;

public sealed class DisconnectMonitor : BackgroundService
{
    private readonly SensorRegistry _registry;
    private readonly AnomalyService _anomalies;
    private readonly IHubContext<TelemetryHub> _hub;
    private readonly SmartXOptions _options;

    public DisconnectMonitor(SensorRegistry registry, AnomalyService anomalies, IHubContext<TelemetryHub> hub, IOptions<SmartXOptions> options)
    {
        _registry = registry;
        _anomalies = anomalies;
        _hub = hub;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (_options.Stage >= 8)
            {
                var now = DateTimeOffset.UtcNow;
                foreach (var sensor in _registry.GetAll())
                {
                    if (!sensor.LastSeen.HasValue) continue;
                    if (now - sensor.LastSeen.Value > TimeSpan.FromSeconds(_options.DisconnectAfterSeconds))
                    {
                        var anomaly = _anomalies.RaiseDisconnect(sensor, now, _options.DisconnectAfterSeconds);
                        if (anomaly is not null)
                            await _hub.Clients.All.SendAsync("anomalyRaised", anomaly, stoppingToken);
                    }
                }
            }
            await Task.Delay(TimeSpan.FromSeconds(4), stoppingToken);
        }
    }
}
