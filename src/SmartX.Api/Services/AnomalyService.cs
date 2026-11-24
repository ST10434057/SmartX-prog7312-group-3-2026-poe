using System.Collections.Concurrent;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

public sealed class AnomalyService
{
    private readonly ConcurrentDictionary<Guid, AnomalyRecord> _records = new();
    private readonly ConcurrentDictionary<string, RollingWindow> _rolling = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<Guid, byte> _disconnectOpen = new();

    public IReadOnlyList<AnomalyRecord> GetRecent(int limit = 50)
        => _records.Values.OrderByDescending(x => x.Timestamp).Take(Math.Clamp(limit, 1, 200)).ToArray();

    public int ActiveCount => _records.Values.Count(x => !x.Acknowledged);

    public AnomalyRecord? Evaluate(SensorProfile sensor, TelemetryPacket<float> packet)
        => EvaluateNumeric(sensor, packet.Metric, packet.Value, packet.Timestamp);

    public AnomalyRecord? Evaluate(SensorProfile sensor, TelemetryPacket<int> packet)
        => EvaluateNumeric(sensor, packet.Metric, packet.Value, packet.Timestamp);

    public AnomalyRecord? Evaluate(SensorProfile sensor, TelemetryPacket<bool> packet)
    {
        if (packet.Metric.Contains("fault", StringComparison.OrdinalIgnoreCase) && packet.Value)
            return Add(sensor, packet.Metric, AnomalySeverity.Warning, "Fault state asserted", "A boolean fault telemetry flag changed to true.", "Inspect the device log and confirm the actuator or sensor wiring.", null, packet.Timestamp);
        return null;
    }

    public AnomalyRecord? RaiseDisconnect(SensorProfile sensor, DateTimeOffset now, int thresholdSeconds)
    {
        if (!_disconnectOpen.TryAdd(sensor.Id, 0)) return null;
        return Add(sensor, "connectivity", AnomalySeverity.Critical, "Sensor disconnected", $"No telemetry has been received for more than {thresholdSeconds} seconds.", "Check power, ESP32 Wi-Fi/mesh connectivity, gateway range and the device configuration file.", null, now);
    }

    public void MarkConnected(Guid sensorId) => _disconnectOpen.TryRemove(sensorId, out _);

    public bool Acknowledge(Guid anomalyId)
    {
        while (_records.TryGetValue(anomalyId, out var current))
        {
            if (_records.TryUpdate(anomalyId, current with { Acknowledged = true }, current)) return true;
        }
        return false;
    }

    private AnomalyRecord? EvaluateNumeric(SensorProfile sensor, string metric, double value, DateTimeOffset timestamp)
    {
        var normalized = metric.Trim().ToLowerInvariant();
        if (normalized.Contains("moisture") && value < 20)
            return Add(sensor, metric, AnomalySeverity.Critical, "Critical moisture drop", $"Moisture reading is {value:0.##}, below the safe 20 threshold.", "Inspect the moisture probe, irrigation valve and recent pump activity.", value, timestamp);
        if (normalized.Contains("temperature") && value > 45)
            return Add(sensor, metric, AnomalySeverity.Critical, "Temperature spike", $"Temperature is {value:0.##}°C, above the configured 45°C threshold.", "Check ventilation, sensor placement and power conditions before issuing any actuator command.", value, timestamp);
        if (normalized.Contains("power") && value > 5000)
            return Add(sensor, metric, AnomalySeverity.Critical, "Power load spike", $"Power telemetry reached {value:0.##} W.", "Inspect the circuit load and compare the latest meter values with the normal operating baseline.", value, timestamp);

        var key = $"{sensor.Id:N}:{normalized}";
        var window = _rolling.GetOrAdd(key, _ => new RollingWindow(12));
        var baseline = window.Snapshot();
        window.Add(value);

        if (baseline.Count >= 5)
        {
            var variance = baseline.Values.Sum(v => Math.Pow(v - baseline.Mean, 2)) / baseline.Count;
            var stdDev = Math.Sqrt(variance);
            var tolerance = Math.Max(stdDev * 3d, Math.Abs(baseline.Mean) * 0.30d + 1d);
            if (Math.Abs(value - baseline.Mean) > tolerance)
            {
                return Add(sensor, metric, AnomalySeverity.Warning, "Anomalous telemetry spike", $"Reading {value:0.##} differs sharply from the rolling mean {baseline.Mean:0.##}.", "Open the diagnostic drill-down, compare the preceding samples and inspect the sensor connection/configuration.", value, timestamp);
            }
        }
        return null;
    }

    private AnomalyRecord Add(SensorProfile sensor, string metric, AnomalySeverity severity, string summary, string detail, string action, double? numeric, DateTimeOffset timestamp)
    {
        var record = new AnomalyRecord(Guid.NewGuid(), sensor.Id, sensor.DisplayName, metric, severity, summary, detail, action, numeric, timestamp);
        _records[record.Id] = record;
        if (_records.Count > 1000)
        {
            foreach (var old in _records.Values.OrderBy(x => x.Timestamp).Take(_records.Count - 1000))
                _records.TryRemove(old.Id, out _);
        }
        return record;
    }

    private sealed class RollingWindow
    {
        private readonly int _capacity;
        private readonly Queue<double> _values = new();
        private readonly object _gate = new();
        public RollingWindow(int capacity) => _capacity = capacity;
        public void Add(double value)
        {
            lock (_gate)
            {
                _values.Enqueue(value);
                while (_values.Count > _capacity) _values.Dequeue();
            }
        }
        public (int Count, double Mean, double[] Values) Snapshot()
        {
            lock (_gate)
            {
                var arr = _values.ToArray();
                return (arr.Length, arr.Length == 0 ? 0 : arr.Average(), arr);
            }
        }
    }
}
