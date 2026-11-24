# Smart-X | Part 3 engineering notes and code structure

## Architecture: integration rather than replacement

`SensorRegistry` (Part 1) owns registration identity and typed gateway endpoints. `SmartXEngine` (Part 2) mirrors those GUIDs and manages FIFO/priority queues, device metadata, alerts, histories and commands. `MeshTopologyService` reads that existing engine snapshot and constructs the mesh graph using **those exact device identifiers**. `TelemetryPumpService` now calls `MeshHistoryService.Add(reading)` after `SmartXEngine.ProcessNextAsync` processes a real packet. Thus there are no parallel, unlinked fake devices or fabricated diagnostic records.

```text
 React App.tsx / 3 active pillars
       |                         |                             |
       v                         v                             v
 Part 1 telemetry         Part 2 stream               Part 3 mesh dashboard
       |                         |                             |
       +------ .NET 10 Minimal API /api/* + /hubs/telemetry ----+
                          |                  |
     Part 1 SensorRegistry/T. Repository     Part 2 SmartXEngine
                          |                  |
              typed HTTP telemetry ---> FIFO / priority ----> TelemetryPumpService
                                                                |
                                                    +-----------+-----------+
                                                    |                       |
                                              Part 2 timeline          Part 3 AVL index
                          |
               Part 3 MeshTopologyService
                          |
               weighted graph + BFS/DFS + MST/Dijkstra
```

## Graph representations and choices

Each `MeshNode` has a GUID-based ID, original MAC, category, zone, operational health and canvas coordinates. The gateway is an explicit virtual root. The in-memory `_links` dictionary stores an undirected logical connection once using canonical `LinkId(a,b)`. For each analysis, `MeshAlgorithms.Adjacency` converts this into neighbour lists in **both** directions, excluding any offline endpoint. This makes traversal `O(V + E)` and avoids `O(V^2)` adjacency matrices for sparse radio networks. The lab validates finite edge weights between 0.1 and 100; all values are illustrative abstract costs.

### Breadth-first search (BFS)

```csharp
var seen = new HashSet<string> { start };
var queue = new Queue<string>();
queue.Enqueue(start);
while (queue.Count > 0) {
    var current = queue.Dequeue();
    foreach (var (next, edge) in adjacency[current])
        if (seen.Add(next)) queue.Enqueue(next);
}
```

BFS visits layer by layer from the gateway. The set difference between registered nodes and BFS-reachable nodes is the list of isolated/offline devices. Adjacency is recomputed when a node changes state. DFS instead uses `Stack<string>` to explore depth-first. Both are demonstrably different strategies with linear graph-traversal complexity.

### Minimum spanning tree (MST)

Prim starts from the gateway and repeatedly selects the cheapest edge leading to an unvisited vertex using `PriorityQueue<(string, MeshLink),(double,string)>`. This produces a minimum-total-weight tree **for the connected component containing the gateway**. A second, algorithmically independent Kruskal implementation sorts edges by weight and uses disjoint-set union with path compression and rank. Both should give the same *total MST cost*, though equal-cost ties can yield different, equally valid trees. The API exposes `primMatchesKruskal` for inspection and the xUnit suite tests known small graphs.

**Key distinction:** MST minimises the **sum of chosen network links**, not the cost of an individual sensor-to-gateway path. The UI therefore labels MST route and Dijkstra route separately rather than misrepresenting the MST as fastest delivery. Production route cost must be calculated from actual physical metrics, not demo weights.

### Dijkstra shortest path / route reconstruction

The priority queue holds accumulated path weights from gateway. Positive weights guarantee correctness. A `previous` map stores `(parent node, link)` and reconstructs the actual ordered node and edge sequence after reaching the selected destination. Returning both sequences drives highlighting in the React SVG. An offline or isolated sensor returns `found:false`, never a fabricated path.

### Self-healing simulation

`MeshTopologyService.SetOffline` stores a simulated offline override in a `HashSet<string>`. A network snapshot consults this flag in addition to the *actual* Part 2 online state, and automatically excludes failed nodes/edges. BFS, Prim and Dijkstra then calculate alternative paths from current adjacency. Operators can restore nodes or remove/reweight links. No real ESP32 commands are issued: this emulates the routing consequences of a mesh fault, rather than implementing an actual Zigbee, Thread or ESP-NOW negotiation protocol. Network state is process-local.

## Custom timestamp AVL tree

Part 2 already uses a `SortedDictionary<DateTimeOffset,List<TelemetryReading>>`, which remains intact. Part 3 adds a **distinct custom self-balancing AVL index** for each device so the assessment can demonstrate explicit tree structure and rotations. The comparison key `(reading.RecordedAt.UtcTicks, reading.Id)` avoids dropping measurements at identical timestamps, an important edge case under high-throughput streams. Node heights are cached and rebalanced after every insertion and minimum deletion. A `HashSet<long>` prevents replayed/backfilled reading IDs from appearing twice.

```csharp
private static Node Balance(Node n) {
    Update(n);
    var factor = HeightOf(n.Left) - HeightOf(n.Right);
    if (factor > 1) {
        if (HeightOf(n.Left!.Left) < HeightOf(n.Left.Right))
            n.Left = RotateLeft(n.Left);     // left-right case
        return RotateRight(n);               // left-left case
    }
    if (factor < -1) {
        if (HeightOf(n.Right!.Right) < HeightOf(n.Right.Left))
            n.Right = RotateRight(n.Right);   // right-left case
        return RotateLeft(n);                 // right-right case
    }
    return n;
}
```

Insertion: `O(log n)` for AVL. Range query: `O(log n + k)` for k readings qualifying in the selected interval, plus bounded result list. Per-sensor capacity is 720 processed readings; oldest readings are dropped to prevent indefinite memory growth. Unlike an unbounded list scan, a range query prunes entire subtrees whose keys fall outside the time window. The dashboard exposes index count, AVL height and tree nodes visited as direct evidence.

**Limitation:** The query produces at most a 720-reading in-memory window, not a persistent record of all historical data. In production, store full telemetry in a time-series database and keep AVL or other caches for hot ranges only.

## Difficult design decisions and mitigations

1. **Identity consistency:** the Part 2 engine already models the same real Part 1 GUIDs. Part 3 reads `SmartXEngine.Snapshot()` to avoid a second registry or made-up sensor IDs.
2. **Historical ordering vs queue priority:** the priority lane can process a newer critical reading ahead of older FIFO readings. The AVL orders by packet event timestamp and stable packet ID, not by processing/arrival order.
3. **Duplicate timestamp collisions:** same-timestamp packets are preserved by the secondary ID key. Backfill deduplicates IDs, and caps prevent unlimited heap growth.
4. **Graph availability vs simulator:** the ESP32 simulator may continue to send telemetry while a node is **deliberately simulated** offline in the mesh. The override is kept separate so a background heartbeat cannot instantly cancel the educational failure demonstration.
5. **MST vs route semantics:** the MST is not silently presented as the shortest path. The dashboard has an explicit algorithm selector and explanatory text.
6. **Performance and contention:** graph edits use a short lock on in-memory edge and offline state; pure graph algorithms run over local snapshots. AVL mutation is separately protected and live telemetry indexing occurs after Part 2's processing step.
7. **Reproducibility:** deterministic demo topology, reset action, algorithm-evidence endpoint and isolated graph/AVL xUnit tests make a manual demo repeatable.

These describe decisions implemented in code, **not a claim that any particular debugging session or result was observed**. Before submitting a personal learning report, record your *actual* development setbacks, error messages, testing actions and resolutions.

## Recommendations with rationale

| Tool / technology | Why it fits | What has to change |
|---|---|---|
| MQTT broker such as EMQX or Mosquitto | Publish/subscribe suited to intermittent IoT devices; message QoS, retained status, topic routing can reduce custom HTTP polling | Add gateway MQTT subscriber and map topic payloads into existing typed API/validation service; provision TLS and device credentials |
| PostgreSQL with TimescaleDB or comparable time-series storage | Time-partitioned retention and indexed range queries beyond the current 720-packet in-memory limit | Persist processed packets with `(device_id,time,id)` index, migrate views to paging and retention policy |
| OpenTelemetry + Prometheus/Grafana | Observe queue backlog, packet ingest latency, routing recomputation, anomaly rates and API failures | Add .NET OTel metrics/tracing and dashboard scrape, control cardinality; replace illustrative claims with measured evidence |
| GitHub Actions CI/CD | Independent dotnet restore/build/test and npm build on each push; repeatable results | Configure branch protection, CI artifact retention, security scanning and deployment credentials |
| Containerised hosted service / Azure IoT platform | Scale gateway handling and introduce secrets management, audit, distributed state | Replace process-local graph with durable state and real device identity; private network, RBAC and secure provisioning |
| ASP.NET authorization + device authentication | Prevent anyone on the internet invoking simulated edits or future real commands | OAuth/OIDC user auth, roles, JWT or mTLS for devices, rate limits per identity, structured audit trail |
| Packet routing based on real link quality | Real mesh delivery depends on RSSI, packet loss, congestion, duty cycle and battery, not just synthetic weights | Gather real measurements, maintain directed/dynamic edge metrics and re-evaluate route choice by physical policy |

## Honest testing report

- **Confirmed in this construction environment:** TypeScript + TSX syntax parsed through locally available TypeScript compiler with no parser errors; source tree and file paths inspected.
- **Not performed here:** .NET 10 compilation and xUnit execution (SDK absent); React production typecheck/build (npm packages missing and offline network); runtime API/HTTP/UI testing; user-specific operational feedback.
- **Required before submission:** run build and tests on user's Windows PC or GitHub Actions and record actual console output/screenshots. Repair any failures before claiming runtime success.

## Security / ethics / restrictions

The whole app is an **educational simulation**. No user authentication, durable topology persistence or hardware-level routing is implemented. The Part 1 encrypted uploader still needs its configured encryption key. Do not expose the development server publicly. Submit only genuine commit histories, measured test results and student-authored learning reflections.
