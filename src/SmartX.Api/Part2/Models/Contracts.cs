using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartX.Api.Part2.Models;

// Part 1 generic payload model: value types remain unboxed along the typed ingest path.
public readonly record struct TelemetryPacket<T>(string DeviceId, T Value, DateTimeOffset RecordedAt, string Source);

// Part 1 operator overloading: numeric sensor aggregates, e.g. meterA + meterB.
public readonly record struct SensorValue(double Amount)
{
    public static SensorValue operator +(SensorValue a, SensorValue b) => new(a.Amount + b.Amount);
    public static SensorValue operator -(SensorValue a, SensorValue b) => new(a.Amount - b.Amount);
    public static bool operator >(SensorValue a, SensorValue b) => a.Amount > b.Amount;
    public static bool operator <(SensorValue a, SensorValue b) => a.Amount < b.Amount;
}

public sealed class Device
{
    public required string Id { get; init; }
    public required string Mac { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public required string Location { get; init; }
    public required string Metric { get; set; }
    public required string Unit { get; set; }
    public double? Min { get; set; }
    public double? Max { get; set; }
    public string OverrideMode { get; set; } = "AUTO";
    public bool Online { get; set; } = true;
    public DateTimeOffset LastSeen { get; set; } = DateTimeOffset.UtcNow;
    public double? LastNumber { get; set; }
    public bool? LastBoolean { get; set; }
    public string Health { get; set; } = "Healthy";
}

public sealed record RegisterDeviceRequest(
    string Id, string Name, string Mac, string Category, string Location, string Metric,
    string Unit, double? Min, double? Max);
public sealed record IngestTelemetryRequest(string DeviceId, JsonElement Value, DateTimeOffset? RecordedAt = null, string Source = "device");
public sealed record CommandRequest(string DeviceId, string Mode);
public sealed record SearchRequest(string Query);
public sealed record TelemetryReading(
    long Id, string DeviceId, DateTimeOffset RecordedAt, string ValueType,
    double? NumberValue, bool? BooleanValue, string Unit, string Severity, string Source,
    string QueueLane);
public sealed record CommandEvent(long Id, string DeviceId, string DeviceName,
    string Mode, string PreviousMode, bool IsUndo, DateTimeOffset At);
public sealed record AlertEvent(string Key, string DeviceId, string DeviceName, string Type,
    string Severity, string Message, DateTimeOffset Since);
// Bounded, chronological audit trail. Resolved alerts remain visible even after the active HashSet is cleared.
public sealed record IncidentJournalEntry(long Id, string Key, string DeviceId, string DeviceName,
    string Severity, string Transition, string Message, DateTimeOffset At);
public sealed record Insight(string Id, string DeviceId, string DeviceName, string Severity,
    string Heading, string Explanation, string SuggestedMode, int EvidenceCount, string Basis);
public sealed record FileAttachment(string Id, string DeviceId, string OriginalName,
    string StoredName, string MediaType, long Size, DateTimeOffset At);
public sealed record ActivityEvent(long Id, string Type, string Message, DateTimeOffset At);
public sealed record QueueCounters(long Accepted, long Processed, long PriorityProcessed,
    long Rejected, int FifoDepth, int PriorityDepth);
public sealed record EngineSnapshot(
    IReadOnlyList<Device> Devices, IReadOnlyList<TelemetryReading> Recent,
    IReadOnlyList<AlertEvent> Alerts, IReadOnlyList<Insight> Insights,
    IReadOnlyList<CommandEvent> Commands, IReadOnlyList<ActivityEvent> Activities,
    QueueCounters Queues, int SearchCount, int Connected, DateTimeOffset GeneratedAt,
    long DuplicateAlertsSuppressed, IReadOnlyList<IncidentJournalEntry> IncidentJournal, int UndoDepth);

public static class DeploymentValidator
{
    // Part 1 recursive validation: detects cycles and imposes a safe maximum depth.
    public static bool Validate(IReadOnlyDictionary<string, string?> parentByNode, string node)
        => ValidateCore(parentByNode, node, new HashSet<string>(StringComparer.OrdinalIgnoreCase), 0);

    private static bool ValidateCore(IReadOnlyDictionary<string, string?> parents,
        string node, HashSet<string> visited, int depth)
    {
        if (depth > 32 || !visited.Add(node) || !parents.TryGetValue(node, out var parent)) return false;
        return parent is null || ValidateCore(parents, parent, visited, depth + 1);
    }
}

public static class BatchHistory
{
    // Part 1 jagged array staging before transferring to List<T>.
    public static List<T> Flatten<T>(T[][] batches)
    {
        var results = new List<T>(batches.Sum(x => x.Length));
        foreach (var batch in batches) results.AddRange(batch);
        return results;
    }
}
