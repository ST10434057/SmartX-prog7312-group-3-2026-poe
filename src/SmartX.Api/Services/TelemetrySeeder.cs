using SmartX.Api.Models;

namespace SmartX.Api.Services;

public sealed class TelemetrySeeder
{
    private readonly SensorRegistry _sensors;
    private readonly TelemetryRepository _repository;
    private readonly TelemetryBatchBuffer _batchBuffer;
    private readonly AnomalyService _anomalies;
    private int _seedRun;

    public TelemetrySeeder(SensorRegistry sensors, TelemetryRepository repository, TelemetryBatchBuffer batchBuffer, AnomalyService anomalies)
    {
        _sensors = sensors;
        _repository = repository;
        _batchBuffer = batchBuffer;
        _anomalies = anomalies;
    }

    public object Seed(int devices, int readingsPerDevice)
    {
        devices = Math.Clamp(devices, 1, 300);
        readingsPerDevice = Math.Clamp(readingsPerDevice, 1, 250);
        var run = Interlocked.Increment(ref _seedRun);
        var random = new Random(7312 + run);
        var created = new List<SensorProfile>();

        for (var i = 0; i < devices; i++)
        {
            // Include a run number so the load-test button remains repeatable instead
            // of silently creating zero devices after the first demonstration.
            var request = new SensorRegistrationRequest(
                $"ESP32-SEED-{run:000}-{i + 1:0000}",
                $"Seed Node R{run:000}-{i + 1:0000}",
                $"Facility A / Zone {(i % 12) + 1}",
                (i % 3) switch
                {
                    0 => SensorCategory.Environmental,
                    1 => SensorCategory.PowerConsumption,
                    _ => SensorCategory.Actuator
                });

            if (_sensors.TryRegister(request, out var sensor, out _) && sensor is not null)
                created.Add(sensor);
        }

        // The raw seed source deliberately starts as a jagged array to prove the LU requirement.
        var raw = _batchBuffer.BuildMockBatches(Math.Max(1, created.Count), readingsPerDevice, random);
        var now = DateTimeOffset.UtcNow;

        for (var i = 0; i < created.Count; i++)
        {
            var sensor = created[i];
            var row = raw[Math.Min(i, raw.Length - 1)];

            for (var r = 0; r < row.Length; r++)
            {
                var timestamp = now.AddMilliseconds(-(row.Length - r) * 100);
                if (sensor.Category == SensorCategory.Environmental)
                {
                    var packet = new TelemetryPacket<float>
                    {
                        DeviceId = sensor.Id,
                        Metric = r % 2 == 0 ? "soil_moisture" : "temperature",
                        Value = r % 2 == 0 ? row[r] : 18f + row[r] / 5f,
                        Unit = r % 2 == 0 ? "%" : "°C",
                        Timestamp = timestamp,
                        CorrelationId = $"seed-{run}-{i}-{r}"
                    };
                    _repository.Add(packet);
                    _anomalies.Evaluate(sensor, packet);
                }
                else if (sensor.Category == SensorCategory.PowerConsumption)
                {
                    var watts = 600 + (int)(row[r] * 35);
                    var packet = new TelemetryPacket<int>
                    {
                        DeviceId = sensor.Id,
                        Metric = "power_wattage",
                        Value = watts,
                        Unit = "W",
                        Timestamp = timestamp,
                        CorrelationId = $"seed-{run}-{i}-{r}"
                    };
                    _repository.Add(packet);
                    _anomalies.Evaluate(sensor, packet);
                }
                else
                {
                    var packet = new TelemetryPacket<bool>
                    {
                        DeviceId = sensor.Id,
                        Metric = "valve_state",
                        Value = r % 2 == 0,
                        Unit = "state",
                        Timestamp = timestamp,
                        CorrelationId = $"seed-{run}-{i}-{r}"
                    };
                    _repository.Add(packet);
                    _anomalies.Evaluate(sensor, packet);
                }

                _sensors.Touch(sensor.Id, timestamp);
            }

            _anomalies.MarkConnected(sensor.Id);
        }

        return new
        {
            seedRun = run,
            devicesRequested = devices,
            devicesCreated = created.Count,
            readingsPerDevice,
            totalPackets = created.Count * readingsPerDevice
        };
    }
}
