using SmartX.Api.Part2.Models;
using SmartX.Api.Part2.Services;
using SmartX.Api.Part3.Algorithms;
using SmartX.Api.Part3.Models;

namespace SmartX.Api.Part3.Services;

/// <summary>
/// Per-sensor timestamp AVL trees. Fed by Part 2's queue consumer, NOT by a separate
/// fake history feed; lazily backfills the pre-existing Part 2 bounded timeline.
/// </summary>
public sealed class MeshHistoryService
{
    private readonly object _gate = new();
    private readonly Dictionary<string, TimestampAvlIndex> _indexes = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _backfilled = new(StringComparer.OrdinalIgnoreCase);

    public void Add(TelemetryReading reading)
    {
        lock (_gate)
        {
            if (!_indexes.TryGetValue(reading.DeviceId, out var index))
                _indexes[reading.DeviceId] = index = new TimestampAvlIndex(720);
            index.Add(reading);
        }
    }

    public MeshHistoryResult Query(string deviceId, SmartXEngine engine, DateTimeOffset? from,
        DateTimeOffset? to, int limit)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("from must be before or equal to to");
        // The snapshot comes from the established Part 2 history; keyed IDs prevent duplicates.
        // Fetch outside the AVL lock to avoid nested locks and reduce writer contention.
        bool needBackfill;
        lock (_gate) needBackfill = _backfilled.Add(deviceId);
        if (needBackfill)
        {
            var previous = engine.History(deviceId, 720);
            foreach (var reading in previous) Add(reading);
        }
        lock (_gate)
        {
            if (!_indexes.TryGetValue(deviceId, out var index))
                _indexes[deviceId] = index = new TimestampAvlIndex(720);
            var (items, visits) = index.Query(from, to, limit);
            return new MeshHistoryResult(deviceId, from, to, index.Count, index.Height, visits, items);
        }
    }
}
