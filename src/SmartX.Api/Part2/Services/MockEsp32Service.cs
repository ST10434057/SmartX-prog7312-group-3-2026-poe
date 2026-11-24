using System.Net.Http.Json;
using SmartX.Api.Part2.Models;

namespace SmartX.Api.Part2.Services;

/// <summary>Simulated ESP32 device traffic enters via the original Part 1 typed HTTP API,
/// ensuring both dashboards see the same ingested readings. No direct engine ingest calls.</summary>
public sealed class MockEsp32Service(SmartXEngine engine, IConfiguration config,
    ILogger<MockEsp32Service> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        if (!config.GetValue("SmartX:SimulationEnabled", true)) return;
        var endpoint = (config.GetValue<string>("SmartX:SimulationApiUrl") ?? "http://127.0.0.1:5088").TrimEnd('/');
        var interval = Math.Clamp(config.GetValue("SmartX:SimulationIntervalMilliseconds", 950), 250, 10000);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        await Task.Delay(2500, token);
        var sequence = 0;
        while (!token.IsCancellationRequested)
        {
            try
            {
                var nodes = engine.Snapshot().Devices;
                if (nodes.Count == 0) { await Task.Delay(interval, token); continue; }
                var burst = sequence == 0 ? nodes.Count * 8 : 1;
                for (var i = 0; i < burst; i++)
                {
                    var d = nodes[(sequence + i) % nodes.Count];
                    var n = sequence + i;
                    var thresholdMin = d.Min ?? 0;
                    var thresholdMax = d.Max ?? 100;
                    var centre = thresholdMin + (thresholdMax - thresholdMin) * .52;
                    var v = centre + Math.Sin(n * .71 + d.Id.Length) * (thresholdMax - thresholdMin) * .19;
                    if (d.Metric.Contains("moisture", StringComparison.OrdinalIgnoreCase) && n > 12 && n % 67 == 0) v = 9;
                    if (d.Metric.Contains("watt", StringComparison.OrdinalIgnoreCase) && n > 12 && n % 83 == 0) v = 8100;
                    var metric = d.Metric.Replace(' ', '_').ToLowerInvariant();
                    var path = d.Category == "Actuator" ? "bool" : d.Category == "Power Consumption" ? "int" : "float";
                    object value = path == "bool" ? d.OverrideMode == "ON" || d.OverrideMode == "AUTO" && (n / 5) % 2 == 0 :
                                   path == "int" ? (object)(int)Math.Max(0, Math.Round(v)) : (object)(float)v;
                    var packet = new { deviceId = Guid.Parse(d.Id), metric,
                        value, unit = d.Unit.Length == 0 ? "state" : d.Unit,
                        timestamp = DateTimeOffset.UtcNow, correlationId = $"esp32-{n}" };
                    using var response = await http.PostAsJsonAsync($"{endpoint}/api/telemetry/{path}", packet, token);
                    if (!response.IsSuccessStatusCode)
                        logger.LogWarning("Simulator got HTTP {Code} for {Device}", response.StatusCode, d.Id);
                }
                sequence += burst;
                await Task.Delay(interval, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "IoT simulator temporarily unavailable; retrying");
                await Task.Delay(3000, token);
            }
        }
    }
}
