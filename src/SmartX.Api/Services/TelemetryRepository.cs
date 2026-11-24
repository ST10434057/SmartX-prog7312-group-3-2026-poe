using Microsoft.Extensions.Options;
using SmartX.Api.Models;
using SmartX.Api.Options;

namespace SmartX.Api.Services;

public sealed class TelemetryRepository
{
    private readonly object _metadataGate = new();
    private DateTimeOffset? _lastIngestionAt;

    public TelemetrySeries<float> FloatSeries { get; }
    public TelemetrySeries<int> IntSeries { get; }
    public TelemetrySeries<bool> BoolSeries { get; }

    public TelemetryRepository(IOptions<SmartXOptions> options)
    {
        var capacity = options.Value.MaxRecentTelemetry;
        FloatSeries = new TelemetrySeries<float>(capacity);
        IntSeries = new TelemetrySeries<int>(capacity);
        BoolSeries = new TelemetrySeries<bool>(capacity);
    }

    public void Add(TelemetryPacket<float> packet)
    {
        FloatSeries.Add(packet);
        MarkIngested(packet.Timestamp);
    }

    public void Add(TelemetryPacket<int> packet)
    {
        IntSeries.Add(packet);
        MarkIngested(packet.Timestamp);
    }

    public void Add(TelemetryPacket<bool> packet)
    {
        BoolSeries.Add(packet);
        MarkIngested(packet.Timestamp);
    }

    /// <summary>Packets currently retained across the three bounded typed buffers.</summary>
    public long BufferedCount => FloatSeries.Count + IntSeries.Count + BoolSeries.Count;

    /// <summary>Lifetime packet count since the API process started.</summary>
    public long TotalReceived => FloatSeries.TotalAdded + IntSeries.TotalAdded + BoolSeries.TotalAdded;

    // Kept for backwards compatibility with any existing code/tests.
    public long Count => BufferedCount;

    public DateTimeOffset? LastIngestionAt
    {
        get { lock (_metadataGate) return _lastIngestionAt; }
    }

    public IReadOnlyList<TelemetryView> GetRecent(int limit)
    {
        var requested = Math.Clamp(limit, 1, 500);
        var views = new List<TelemetryView>(requested * 3);
        views.AddRange(FloatSeries.Latest(requested).Select(ToView));
        views.AddRange(IntSeries.Latest(requested).Select(ToView));
        views.AddRange(BoolSeries.Latest(requested).Select(ToView));
        return views.OrderByDescending(x => x.Timestamp).Take(requested).ToArray();
    }

    public IReadOnlyList<TelemetryView> GetForDevice(Guid deviceId, string? metric, int limit)
    {
        var requested = Math.Clamp(limit, 1, 200);
        // Pull a wider typed window before filtering so a busy device with several
        // metrics still returns enough points for the selected diagnostic signal.
        var scan = Math.Min(500, Math.Max(requested * 6, requested));
        var views = new List<TelemetryView>(scan * 3);
        views.AddRange(FloatSeries.ForDevice(deviceId, scan).Select(ToView));
        views.AddRange(IntSeries.ForDevice(deviceId, scan).Select(ToView));
        views.AddRange(BoolSeries.ForDevice(deviceId, scan).Select(ToView));

        IEnumerable<TelemetryView> query = views;
        if (!string.IsNullOrWhiteSpace(metric))
            query = query.Where(x => string.Equals(x.Metric, metric.Trim(), StringComparison.OrdinalIgnoreCase));

        return query.OrderByDescending(x => x.Timestamp).Take(requested).ToArray();
    }

    private void MarkIngested(DateTimeOffset timestamp)
    {
        lock (_metadataGate)
        {
            if (!_lastIngestionAt.HasValue || timestamp > _lastIngestionAt.Value)
                _lastIngestionAt = timestamp;
        }
    }

    private static TelemetryView ToView(TelemetryPacket<float> x)
        => new(x.DeviceId, x.Metric, "float", x.Value, null, x.Unit, x.Timestamp, x.CorrelationId);

    private static TelemetryView ToView(TelemetryPacket<int> x)
        => new(x.DeviceId, x.Metric, "int", x.Value, null, x.Unit, x.Timestamp, x.CorrelationId);

    private static TelemetryView ToView(TelemetryPacket<bool> x)
        => new(x.DeviceId, x.Metric, "bool", null, x.Value, x.Unit, x.Timestamp, x.CorrelationId);
}
