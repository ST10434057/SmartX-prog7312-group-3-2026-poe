namespace SmartX.Api.Models;

/// <summary>
/// Reusable, strongly-typed telemetry envelope. The generic type parameter keeps
/// float, int and bool payloads strongly typed end-to-end and avoids using object
/// as the value carrier in the ingestion path.
/// </summary>
public sealed record TelemetryPacket<T> where T : struct
{
    public required Guid DeviceId { get; init; }
    public required string Metric { get; init; }
    public required T Value { get; init; }
    public required string Unit { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public string? CorrelationId { get; init; }
}

public sealed record TelemetryView(
    Guid DeviceId,
    string Metric,
    string ValueType,
    double? NumericValue,
    bool? BooleanValue,
    string Unit,
    DateTimeOffset Timestamp,
    string? CorrelationId);
