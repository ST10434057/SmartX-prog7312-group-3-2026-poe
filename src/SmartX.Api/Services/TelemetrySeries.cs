using SmartX.Api.Models;

namespace SmartX.Api.Services;

/// <summary>
/// A bounded, strongly typed circular telemetry buffer. Adds are O(1) and do not
/// shift thousands of existing list entries when the buffer reaches capacity.
/// This keeps primitive payloads strongly typed while remaining suitable for a
/// high-throughput IoT gateway.
/// </summary>
public sealed class TelemetrySeries<T> where T : struct
{
    private readonly object _gate = new();
    private readonly TelemetryPacket<T>?[] _buffer;
    private int _start;
    private int _count;
    private long _totalAdded;

    public TelemetrySeries(int capacity)
    {
        _buffer = new TelemetryPacket<T>[Math.Max(100, capacity)];
    }

    public void Add(TelemetryPacket<T> packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        lock (_gate)
        {
            if (_count < _buffer.Length)
            {
                var writeIndex = (_start + _count) % _buffer.Length;
                _buffer[writeIndex] = packet;
                _count++;
            }
            else
            {
                // Overwrite the oldest packet and advance the logical start.
                _buffer[_start] = packet;
                _start = (_start + 1) % _buffer.Length;
            }

            _totalAdded++;
        }
    }

    public IReadOnlyList<TelemetryPacket<T>> Latest(int limit)
    {
        lock (_gate)
        {
            var take = Math.Min(Math.Clamp(limit, 1, _buffer.Length), _count);
            var result = new TelemetryPacket<T>[take];
            var firstLogicalIndex = _count - take;

            for (var i = 0; i < take; i++)
            {
                result[i] = _buffer[(_start + firstLogicalIndex + i) % _buffer.Length]!;
            }

            return result;
        }
    }

    public IReadOnlyList<TelemetryPacket<T>> ForDevice(Guid deviceId, int limit)
    {
        lock (_gate)
        {
            var requested = Math.Clamp(limit, 1, _buffer.Length);
            var newestFirst = new List<TelemetryPacket<T>>(Math.Min(requested, _count));

            for (var logical = _count - 1; logical >= 0 && newestFirst.Count < requested; logical--)
            {
                var item = _buffer[(_start + logical) % _buffer.Length];
                if (item is not null && item.DeviceId == deviceId)
                    newestFirst.Add(item);
            }

            newestFirst.Reverse();
            return newestFirst;
        }
    }

    /// <summary>Number of packets currently retained in the bounded buffer.</summary>
    public long Count
    {
        get { lock (_gate) return _count; }
    }

    /// <summary>Total packets accepted by this typed series since process start.</summary>
    public long TotalAdded
    {
        get { lock (_gate) return _totalAdded; }
    }
}
