using System.Collections.ObjectModel;
using System.Globalization;
using SmartX.Api.Part2.Models;

namespace SmartX.Api.Part2.Services;

/// <summary>
/// Process-local gateway engine. All mutable structures share one short critical section;
/// snapshots are detached before the API serialises them. Production deployments would
/// substitute durable storage and a broker while retaining this contract.
/// </summary>
public sealed class SmartXEngine(IConfiguration configuration)
{
    private readonly object _sync = new();
    private readonly SemaphoreSlim _pendingSignal = new(0);
    private readonly Dictionary<string, Device> _devices = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _macToId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SortedDictionary<DateTimeOffset, List<TelemetryReading>>> _timelines
        = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _historyCounts = new(StringComparer.OrdinalIgnoreCase);
    // Priority processing can overtake an older FIFO reading: preserve the newest event-time state.
    private readonly Dictionary<string, DateTimeOffset> _lastStateRecordedAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<TelemetryReading> _fifo = new();
    private readonly PriorityQueue<TelemetryReading, (int Severity, long Order)> _priority = new();
    private readonly HashSet<string> _activeErrorKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AlertEvent> _activeAlerts = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IncidentJournalEntry> _incidentJournal = [];
    private readonly Stack<CommandEvent> _undo = new();
    private readonly List<CommandEvent> _commandLog = [];
    private readonly List<ActivityEvent> _activities = [];
    private readonly Queue<TelemetryReading> _recent = new();
    private readonly List<(string Query, DateTimeOffset At)> _searchHistory = [];
    // Learning signal = searches closely followed by a command on a matching device/category/zone.
    private readonly Dictionary<(string DeviceId, string Mode, string Query), int> _searchCommandPairs = new();
    private readonly Dictionary<string, List<FileAttachment>> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _capacity = Math.Clamp(configuration.GetValue("SmartX:MaxQueueDepth", 20000), 100, 100000);
    private readonly int _disconnectAfterSeconds = Math.Clamp(configuration.GetValue("SmartX:DisconnectSeconds", 75), 20, 3600);
    private long _sequence;
    private long _accepted;
    private long _processed;
    private long _priorityProcessed;
    private long _rejected;
    private long _duplicateAlertsSuppressed;

    public (bool Ok, string Error) Register(RegisterDeviceRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Id) || r.Id.Length > 50 ||
            string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 100 ||
            string.IsNullOrWhiteSpace(r.Location) || r.Location.Length > 120 ||
            string.IsNullOrWhiteSpace(r.Metric) || r.Metric.Length > 90 ||
            r.Unit?.Length > 20 ||
            !System.Text.RegularExpressions.Regex.IsMatch(r.Mac ?? "", @"^([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}$") ||
            r.Category is not ("Environmental" or "Power Consumption" or "Actuator") ||
            (r.Min.HasValue && !double.IsFinite(r.Min.Value)) ||
            (r.Max.HasValue && !double.IsFinite(r.Max.Value)) ||
            (r.Min.HasValue && r.Max.HasValue && r.Min > r.Max))
            return (false, "Invalid device record. Check ID, unique MAC address, category, metric, location and threshold range.");
        var id = r.Id.Trim();
        var mac = (r.Mac ?? string.Empty).Trim().ToUpperInvariant();
        lock (_sync)
        {
            if (_devices.ContainsKey(id) || _macToId.ContainsKey(mac)) return (false, "Device ID or MAC address already exists.");
            _devices[id] = new Device
            {
                Id = id, Mac = mac, Name = r.Name.Trim(), Category = r.Category,
                Location = r.Location.Trim(), Metric = r.Metric.Trim(), Unit = r.Unit ?? "",
                Min = r.Min, Max = r.Max
            };
            _macToId.Add(mac, id);
            _timelines.Add(id, new SortedDictionary<DateTimeOffset, List<TelemetryReading>>());
            _historyCounts.Add(id, 0);
            _files.Add(id, new List<FileAttachment>());
            AddActivity("registration", $"{id} registered in {r.Location}");
        }
        return (true, "registered");
    }

    /// <summary>Copy Part 1 sensors into the same command engine, retaining original GUID identities.</summary>
    public void EnsureSensor(SmartX.Api.Models.SensorProfile sensor)
    {
        var metric = sensor.Category switch
        {
            SmartX.Api.Models.SensorCategory.Environmental => "Soil moisture",
            SmartX.Api.Models.SensorCategory.PowerConsumption => "power_wattage",
            _ => "Relay"
        };
        var category = sensor.Category switch
        {
            SmartX.Api.Models.SensorCategory.Environmental => "Environmental",
            SmartX.Api.Models.SensorCategory.PowerConsumption => "Power Consumption",
            _ => "Actuator"
        };
        var unit = sensor.Category switch
        {
            SmartX.Api.Models.SensorCategory.Environmental => "%",
            SmartX.Api.Models.SensorCategory.PowerConsumption => "W",
            _ => "state"
        };
        var minimum = sensor.Category == SmartX.Api.Models.SensorCategory.Environmental ? 20d :
                      sensor.Category == SmartX.Api.Models.SensorCategory.PowerConsumption ? 0d : (double?)null;
        var maximum = sensor.Category == SmartX.Api.Models.SensorCategory.Environmental ? 100d :
                      sensor.Category == SmartX.Api.Models.SensorCategory.PowerConsumption ? 5000d : (double?)null;
        var id = sensor.Id.ToString();
        lock (_sync)
        {
            if (_devices.ContainsKey(id)) return;
        }
        Register(new RegisterDeviceRequest(id, sensor.DisplayName, NormalizeMac(sensor.UniqueIdentifier, sensor.Id),
            category, sensor.Location, metric, unit, minimum, maximum));
    }

    public void EnsureRegistry(SmartX.Api.Services.SensorRegistry registry)
    {
        foreach (var sensor in registry.GetAll()) EnsureSensor(sensor);
    }

    private static string NormalizeMac(string identifier, Guid id)
    {
        if (System.Text.RegularExpressions.Regex.IsMatch(identifier,
            @"^([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}$")) return identifier;
        var bytes = id.ToByteArray();
        return $"02:{bytes[0]:X2}:{bytes[1]:X2}:{bytes[2]:X2}:{bytes[3]:X2}:{bytes[4]:X2}";
    }

    public void Unregister(string key)
    {
        lock (_sync)
        {
            if (!_devices.Remove(key, out var device)) return;
            _macToId.Remove(device.Mac);
            _timelines.Remove(key);
            _historyCounts.Remove(key);
            _lastStateRecordedAt.Remove(key);
            _files.Remove(key);
            foreach (var type in new[] { "disconnected", "range" }) RemoveAlert(key, type);
            AddActivity("registration", $"{device.Name} unregistered");
        }
    }

    public bool TryGetDevice(string key, out Device? device)
    {
        lock (_sync)
        {
            if (_macToId.TryGetValue(key, out var id)) key = id;
            device = _devices.TryGetValue(key, out var d) ? Copy(d) : null;
            return device is not null;
        }
    }

    public void UpdateSignal(string key, string metric, string unit)
    {
        lock (_sync)
        {
            if (_devices.TryGetValue(key, out var device))
            {
                device.Metric = metric;
                device.Unit = unit;
                if (metric.Contains("moisture", StringComparison.OrdinalIgnoreCase))
                { device.Min = 20; device.Max = 100; }
                else if (metric.Contains("temperature", StringComparison.OrdinalIgnoreCase))
                { device.Min = 0; device.Max = 45; }
                else if (metric.Contains("power", StringComparison.OrdinalIgnoreCase) || metric.Contains("watt", StringComparison.OrdinalIgnoreCase))
                { device.Min = 0; device.Max = 5000; }
            }
        }
    }

    public (bool Ok, string Error, TelemetryReading? Accepted) Ingest(IngestTelemetryRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.DeviceId)) return (false, "Device identifier is required.", null);
        string id;
        Device d;
        lock (_sync)
        {
            id = _macToId.TryGetValue(r.DeviceId.Trim(), out var mapped) ? mapped : r.DeviceId.Trim();
            if (!_devices.TryGetValue(id, out var matched)) return (false, "Unknown device. Register it first.", null);
            d = matched;
        }

        var at = r.RecordedAt ?? DateTimeOffset.UtcNow;
        if (at < DateTimeOffset.UtcNow.AddDays(-30) || at > DateTimeOffset.UtcNow.AddMinutes(5))
            return (false, "Timestamp must be within the previous 30 days and not more than five minutes ahead.", null);
        var source = string.IsNullOrWhiteSpace(r.Source) ? "device" : r.Source[..Math.Min(r.Source.Length, 40)];
        TelemetryReading read;
        switch (r.Value.ValueKind)
        {
            case System.Text.Json.JsonValueKind.True:
            case System.Text.Json.JsonValueKind.False:
                read = BuildReading(new TelemetryPacket<bool>(id, r.Value.GetBoolean(), at, source), d);
                break;
            case System.Text.Json.JsonValueKind.Number:
                if (r.Value.TryGetInt32(out var integer))
                    read = BuildReading(new TelemetryPacket<int>(id, integer, at, source), d);
                else if (r.Value.TryGetDouble(out var number) && double.IsFinite(number))
                    read = BuildReading(new TelemetryPacket<double>(id, number, at, source), d);
                else return (false, "Numeric telemetry must be a finite number.", null);
                break;
            default:
                return (false, "Telemetry value must be a number or a boolean.", null);
        }
        lock (_sync)
        {
            if (_fifo.Count + _priority.Count >= _capacity)
            {
                _rejected++;
                return (false, "Queue is at capacity; retry with backoff.", null);
            }
            var idNumber = ++_sequence;
            var urgent = read.Severity == "Critical";
            read = read with { Id = idNumber, QueueLane = urgent ? "PRIORITY" : "FIFO" };
            if (urgent) _priority.Enqueue(read, (0, idNumber));
            else _fifo.Enqueue(read);
            _accepted++;
        }
        _pendingSignal.Release();
        return (true, "accepted", read);
    }

    private static TelemetryReading BuildReading(TelemetryPacket<bool> p, Device d)
        => new(0, p.DeviceId, p.RecordedAt, "boolean", null, p.Value, d.Unit, "Normal", p.Source, "FIFO");
    private static TelemetryReading BuildReading(TelemetryPacket<int> p, Device d)
        => BuildNumber(p.DeviceId, p.RecordedAt, p.Value, "integer", p.Source, d);
    private static TelemetryReading BuildReading(TelemetryPacket<double> p, Device d)
        => BuildNumber(p.DeviceId, p.RecordedAt, p.Value, "float", p.Source, d);
    private static TelemetryReading BuildNumber(string id, DateTimeOffset at, double value, string type, string source, Device d)
    {
        var outOfRange = (d.Min.HasValue && value < d.Min) || (d.Max.HasValue && value > d.Max);
        var nearLimit = !outOfRange && d.Min.HasValue && d.Max.HasValue && d.Max > d.Min &&
            (value < d.Min + (d.Max - d.Min) * 0.08 || value > d.Max - (d.Max - d.Min) * 0.08);
        return new TelemetryReading(0, id, at, type, value, null, d.Unit,
            outOfRange ? "Critical" : nearLimit ? "Warning" : "Normal", source, "FIFO");
    }

    public async Task<TelemetryReading?> ProcessNextAsync(CancellationToken token)
    {
        await _pendingSignal.WaitAsync(token);
        lock (_sync)
        {
            TelemetryReading r;
            if (_priority.Count > 0)
            {
                r = _priority.Dequeue();
                _priorityProcessed++;
            }
            else if (_fifo.Count > 0) r = _fifo.Dequeue();
            else return null;
            _processed++;
            if (!_devices.TryGetValue(r.DeviceId, out var d)) return r;
            // An urgent reading may be processed before a previously queued FIFO reading.
            // Store every packet in history, but do not let stale event time overwrite current health.
            var isNewest = !_lastStateRecordedAt.TryGetValue(r.DeviceId, out var previousAt) ||
                r.RecordedAt >= previousAt;
            if (isNewest)
            {
                _lastStateRecordedAt[r.DeviceId] = r.RecordedAt;
                d.LastSeen = DateTimeOffset.UtcNow;
                d.Online = true;
                d.LastNumber = r.NumberValue;
                d.LastBoolean = r.BooleanValue;
                d.Health = r.Severity == "Critical" ? "Critical" : r.Severity == "Warning" ? "Warning" : "Healthy";
                RemoveAlert(r.DeviceId, "disconnected");
                if (r.Severity is "Critical" or "Warning")
                {
                    SetAlert(r.DeviceId, "range", r.Severity,
                        $"{d.Metric} reading {FormatValue(r)} is {r.Severity.ToLowerInvariant()} (expected {d.Min?.ToString(CultureInfo.InvariantCulture) ?? "-"}–{d.Max?.ToString(CultureInfo.InvariantCulture) ?? "-"} {d.Unit})");
                    if (r.Severity == "Critical") AddActivity("priority", $"Priority lane: {d.Name} · {FormatValue(r)}");
                }
                else RemoveAlert(r.DeviceId, "range");
            }
            var timeline = _timelines[r.DeviceId];
            if (!timeline.TryGetValue(r.RecordedAt, out var list)) timeline.Add(r.RecordedAt, list = []);
            list.Add(r);
            // Memory bound: at most 720 readings per device, even for identical timestamps.
            _historyCounts[r.DeviceId]++;
            while (_historyCounts[r.DeviceId] > 720)
            {
                var oldest = timeline.First();
                oldest.Value.RemoveAt(0);
                if (oldest.Value.Count == 0) timeline.Remove(oldest.Key);
                _historyCounts[r.DeviceId]--;
            }
            _recent.Enqueue(r);
            while (_recent.Count > 220) _recent.Dequeue();
            return r;
        }
    }

    public QueueCounters GetCounters()
    {
        lock (_sync) return new(_accepted, _processed, _priorityProcessed, _rejected, _fifo.Count, _priority.Count);
    }

    public void CheckDisconnects()
    {
        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var d in _devices.Values)
            {
                if (d.LastSeen.AddSeconds(_disconnectAfterSeconds) >= now || !d.Online) continue;
                d.Online = false;
                d.Health = "Offline";
                _lastStateRecordedAt[d.Id] = now;
                if (SetAlert(d.Id, "disconnected", "Critical", "No heartbeat received within the disconnect threshold"))
                    AddActivity("disconnect", $"{d.Name} timed out");
            }
        }
    }

    public bool Disconnect(string key)
    {
        lock (_sync)
        {
            if (_macToId.TryGetValue(key, out var id)) key = id;
            if (!_devices.TryGetValue(key, out var d)) return false;
            d.Online = false;
            d.Health = "Offline";
            _lastStateRecordedAt[key] = DateTimeOffset.UtcNow;
            if (SetAlert(key, "disconnected", "Critical", "Device disconnected (simulation)"))
                AddActivity("disconnect", $"{d.Name} simulated disconnect");
            return true;
        }
    }

    /// <summary>
    /// Local demonstration only: simulate a heartbeat returning after a disconnect.
    /// Real hardware must reconnect via the typed telemetry endpoint instead.
    /// </summary>
    public bool SimulateHeartbeat(string key)
    {
        lock (_sync)
        {
            if (_macToId.TryGetValue(key, out var id)) key = id;
            if (!_devices.TryGetValue(key, out var device)) return false;
            device.Online = true;
            device.LastSeen = DateTimeOffset.UtcNow;
            _lastStateRecordedAt[key] = device.LastSeen;
            RemoveAlert(key, "disconnected");
            var rangeKey = $"{key}:range";
            device.Health = _activeAlerts.TryGetValue(rangeKey, out var rangeAlert) ?
                rangeAlert.Severity : "Healthy";
            AddActivity("reconnect", $"{device.Name}: simulated heartbeat restored");
            return true;
        }
    }

    public (bool Ok, string Error, CommandEvent? Command) SendCommand(CommandRequest r)
    {
        lock (_sync)
        {
            var key = r.DeviceId?.Trim() ?? "";
            if (_macToId.TryGetValue(key, out var id)) key = id;
            if (!_devices.TryGetValue(key, out var d)) return (false, "Unknown device.", null);
            if (d.Category != "Actuator") return (false, "Commands apply to controllable actuators (pumps, valves and relays) only.", null);
            var mode = (r.Mode ?? "").Trim().ToUpperInvariant();
            if (mode is not ("ON" or "OFF" or "AUTO")) return (false, "Mode must be ON, OFF or AUTO.", null);
            if (mode == d.OverrideMode) return (false, "The device is already in that mode.", null);
            var evt = new CommandEvent(++_sequence, d.Id, d.Name, mode, d.OverrideMode, false, DateTimeOffset.UtcNow);
            _undo.Push(evt);
            d.OverrideMode = mode;
            _commandLog.Add(evt);
            Trim(_commandLog, 250);
            LearnFromSearch(evt, d);
            AddActivity("command", $"{d.Name}: {evt.PreviousMode} → {mode}");
            return (true, "issued", evt);
        }
    }

    private void LearnFromSearch(CommandEvent command, Device device)
    {
        var recent = _searchHistory.Where(s => command.At - s.At <= TimeSpan.FromMinutes(3))
            .TakeLast(10).Select(x => x.Query).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var query in recent)
        {
            var match = device.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        device.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        device.Location.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        _devices.Values.Any(other =>
                            (other.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                             other.Metric.Contains(query, StringComparison.OrdinalIgnoreCase)) &&
                            other.Location.Split('/')[0].Trim().Equals(device.Location.Split('/')[0].Trim(), StringComparison.OrdinalIgnoreCase));
            if (!match) continue;
            var key = (device.Id, command.Mode, query);
            _searchCommandPairs[key] = _searchCommandPairs.GetValueOrDefault(key) + 1;
        }
    }

    public (bool Ok, string Error, CommandEvent? Command) UndoLast()
    {
        lock (_sync)
        {
            while (_undo.TryPop(out var prev))
            {
                if (!_devices.TryGetValue(prev.DeviceId, out var device)) continue;
                var now = new CommandEvent(++_sequence, device.Id, device.Name, prev.PreviousMode,
                    device.OverrideMode, true, DateTimeOffset.UtcNow);
                device.OverrideMode = prev.PreviousMode;
                _commandLog.Add(now);
                Trim(_commandLog, 250);
                AddActivity("undo", $"Undo: {device.Name} returned to {now.Mode}");
                return (true, "undone", now);
            }
            return (false, "Nothing to undo.", null);
        }
    }

    public void RecordSearch(string query)
    {
        query = (query ?? "").Trim();
        if (query.Length < 2) return;
        query = query[..Math.Min(query.Length, 70)];
        lock (_sync)
        {
            // Group repeated debounced input rather than treating every keystroke as a new user intent.
            if (_searchHistory.Count > 0 &&
                _searchHistory[^1].Query.Equals(query, StringComparison.OrdinalIgnoreCase) &&
                DateTimeOffset.UtcNow - _searchHistory[^1].At < TimeSpan.FromSeconds(8)) return;
            _searchHistory.Add((query, DateTimeOffset.UtcNow));
            Trim(_searchHistory, 300);
        }
    }

    public EngineSnapshot Snapshot(string? search = null, string? category = null, bool alertOnly = false)
    {
        lock (_sync)
        {
            IEnumerable<Device> devices = _devices.Values;
            if (!string.IsNullOrWhiteSpace(search)) devices = devices.Where(d =>
                d.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                d.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                d.Mac.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                d.Location.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                d.Metric.Contains(search, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(category) && category != "All")
                devices = devices.Where(d => d.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
            if (alertOnly) devices = devices.Where(d => _activeAlerts.Values.Any(a => a.DeviceId == d.Id));
            return new EngineSnapshot(devices.Select(Copy).OrderBy(d => d.Id).ToList(),
                _recent.Reverse().Take(85).ToList(),
                _activeAlerts.Values.OrderBy(a => a.Severity == "Critical" ? 0 : 1).ThenByDescending(a => a.Since).ToList(),
                BuildInsights(),
                _commandLog.TakeLast(70).Reverse().ToList(),
                _activities.TakeLast(55).Reverse().ToList(),
                new QueueCounters(_accepted, _processed, _priorityProcessed, _rejected, _fifo.Count, _priority.Count),
                _searchHistory.Count, _devices.Values.Count(d => d.Online), DateTimeOffset.UtcNow,
                _duplicateAlertsSuppressed,
                _incidentJournal.TakeLast(80).Reverse().ToList(), _undo.Count);
        }
    }

    private List<Insight> BuildInsights()
    {
        var insights = new List<Insight>();
        foreach (var alert in _activeAlerts.Values.OrderByDescending(x => x.Severity == "Critical").ThenBy(x => x.Since))
        {
            if (!_devices.TryGetValue(alert.DeviceId, out var d)) continue;
            if (alert.Type == "disconnected")
            {
                insights.Add(new Insight($"offline-{d.Id}", d.Id, d.Name, "Critical", "Investigate disconnected node",
                    $"{d.Name} is offline. Inspect power, Wi-Fi/ESP-NOW link and last heartbeat before overriding equipment.",
                    "", 1, "Unique disconnect HashSet + heartbeat state"));
            }
            else if (d.Metric.Contains("moisture", StringComparison.OrdinalIgnoreCase) && d.LastNumber < d.Min)
            {
                var pump = _devices.Values.FirstOrDefault(p => p.Category == "Actuator" &&
                    p.Location.Equals(d.Location, StringComparison.OrdinalIgnoreCase) && p.Name.Contains("Pump", StringComparison.OrdinalIgnoreCase));
                if (pump is not null)
                    insights.Add(new Insight($"dry-{d.Id}", pump.Id, pump.Name, "Critical", "Consider irrigation override",
                        $"{d.Name} reported {d.LastNumber:0.#}% below {d.Min:0.#}% minimum. Review {pump.Name} and consider ON only after checking reservoir and safety interlocks.",
                        "ON", 1, "Threshold anomaly + same-zone device correlation"));
                else insights.Add(new Insight($"dry-{d.Id}", d.Id, d.Name, "Critical", "Low moisture requires investigation",
                    $"{d.Name} is below its configured threshold; inspect irrigation in this zone.", "", 1, "Threshold anomaly"));
            }
            else insights.Add(new Insight($"range-{d.Id}", d.Id, d.Name, alert.Severity, "Review abnormal telemetry",
                $"{alert.Message}. Inspect the device history and confirm calibration or electrical load.", "", 1, "Range threshold + ordered telemetry log"));
        }
        foreach (var pattern in _searchCommandPairs.Where(p => p.Value >= 2).OrderByDescending(p => p.Value).Take(6))
        {
            if (!_devices.TryGetValue(pattern.Key.DeviceId, out var d) || _activeAlerts.Values.Any(a => a.DeviceId == d.Id)) continue;
            insights.Add(new Insight($"pattern-{d.Id}-{pattern.Key.Mode}-{pattern.Key.Query}", d.Id, d.Name,
                "Info", "Learned operator workflow",
                $"After searching “{pattern.Key.Query}”, operators issued {pattern.Key.Mode} to {d.Name} {pattern.Value} times. Review this action when similar conditions occur.",
                pattern.Key.Mode, pattern.Value, "Search → command association count (observed, not probability)"));
        }
        if (insights.Count == 0)
            insights.Add(new Insight("baseline", "", "All systems", "Info", "Monitoring baseline is healthy",
                "No active anomalous sensor readings. New searches, alerts and commands will produce evidence-based recommendations.", "", 0, "Deterministic baseline"));
        return insights.Take(12).ToList();
    }

    public IReadOnlyList<TelemetryReading> History(string key, int limit = 120, DateTimeOffset? from = null, DateTimeOffset? to = null)
    {
        lock (_sync)
        {
            if (_macToId.TryGetValue(key, out var id)) key = id;
            if (!_timelines.TryGetValue(key, out var t)) return [];
            return t.Where(x => (!from.HasValue || x.Key >= from.Value) && (!to.HasValue || x.Key <= to.Value))
                .SelectMany(x => x.Value).TakeLast(Math.Clamp(limit, 1, 1000)).ToList();
        }
    }

    public IReadOnlyList<FileAttachment> Files(string deviceId)
    {
        lock (_sync) return _files.TryGetValue(deviceId, out var f) ? f.ToList() : [];
    }

    public bool AddAttachment(FileAttachment attachment)
    {
        lock (_sync)
        {
            if (!_files.TryGetValue(attachment.DeviceId, out var items)) return false;
            items.Add(attachment);
            AddActivity("attachment", $"Attachment added to {attachment.DeviceId}: {attachment.OriginalName}");
            return true;
        }
    }

    public FileAttachment? FindAttachment(string deviceId, string fileId)
    {
        lock (_sync) return _files.TryGetValue(deviceId, out var items) ? items.FirstOrDefault(f => f.Id == fileId) : null;
    }

    // Returns true only for a new incident. Repeated alerts do not generate additional
    // incident events; its severity can be updated without resetting the initial time.
    private bool SetAlert(string deviceId, string type, string severity, string message)
    {
        var key = $"{deviceId}:{type}";
        if (!_activeErrorKeys.Add(key))
        {
            _duplicateAlertsSuppressed++;
            // A repeated key is not another incident; its latest severity/message
            // may change as real sensor readings fluctuate.
            if (_activeAlerts.TryGetValue(key, out var existing))
                _activeAlerts[key] = existing with { Severity = severity, Message = message };
            return false;
        }
        var now = DateTimeOffset.UtcNow;
        var name = _devices[deviceId].Name;
        _activeAlerts[key] = new AlertEvent(key, deviceId, name, type,
            severity, message, now);
        _incidentJournal.Add(new IncidentJournalEntry(++_sequence, key, deviceId, name,
            severity, "OPENED", message, now));
        Trim(_incidentJournal, 300);
        return true;
    }

    public long DuplicateAlertsSuppressed
    {
        get { lock (_sync) return _duplicateAlertsSuppressed; }
    }

    private void RemoveAlert(string deviceId, string type)
    {
        var key = $"{deviceId}:{type}";
        _activeErrorKeys.Remove(key);
        if (_activeAlerts.Remove(key, out var previous))
        {
            _incidentJournal.Add(new IncidentJournalEntry(++_sequence, previous.Key, previous.DeviceId,
                previous.DeviceName, previous.Severity, "RESOLVED", previous.Message, DateTimeOffset.UtcNow));
            Trim(_incidentJournal, 300);
        }
    }

    private void AddActivity(string type, string message)
    {
        _activities.Add(new ActivityEvent(++_sequence, type, message, DateTimeOffset.UtcNow));
        Trim(_activities, 250);
    }

    private static void Trim<T>(List<T> list, int cap)
    {
        if (list.Count > cap) list.RemoveRange(0, list.Count - cap);
    }

    private static string FormatValue(TelemetryReading r)
        => r.BooleanValue.HasValue ? r.BooleanValue.Value.ToString() : $"{r.NumberValue:0.##} {r.Unit}";

    private static Device Copy(Device d) => new()
    {
        Id = d.Id, Mac = d.Mac, Name = d.Name, Category = d.Category, Location = d.Location,
        Metric = d.Metric, Unit = d.Unit, Min = d.Min, Max = d.Max,
        OverrideMode = d.OverrideMode, Online = d.Online, LastSeen = d.LastSeen,
        LastNumber = d.LastNumber, LastBoolean = d.LastBoolean, Health = d.Health
    };
}
