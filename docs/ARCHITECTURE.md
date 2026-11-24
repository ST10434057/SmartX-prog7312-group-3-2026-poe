# Smart-X Part 1 Architecture

## Runtime flow

1. A user registers a sensor in the React dashboard.
2. The client sends the profile to the ASP.NET Core Minimal API.
3. Telemetry simulation sends a strongly typed payload to one of three typed endpoints: float, int or bool.
4. The backend stores values in `TelemetrySeries<T>` without using `object` as the ingestion value carrier.
5. The sensor `LastSeen` timestamp is updated.
6. `AnomalyService` checks explicit IoT thresholds and rolling deviation.
7. When a warning is raised, SignalR immediately pushes the anomaly to the dashboard.
8. `DisconnectMonitor` independently checks stale `LastSeen` timestamps and creates a critical disconnect event.
9. The Live Anomaly Spotlight presents the abnormal event, its context and a troubleshooting recommendation.

## Strong typing

`TelemetryPacket<T>` is used as `TelemetryPacket<float>`, `TelemetryPacket<int>` and `TelemetryPacket<bool>`. The repository holds independent `TelemetrySeries<T>` collections. A unified display DTO is created only at the API presentation boundary.

## Data-structure evidence

### Jagged arrays

The mock gateway first holds raw batches as `float[][]`. `TelemetryBatchBuffer.AnalyzeAndTransfer` allocates a `List<float>` with exact capacity and transfers each row. This directly demonstrates the brief's requirement to manage sequential historical raw telemetry arrays before using optimised generic collections.

### Recursion

`DeploymentValidator.ValidateRecursive` walks `Facility -> Zone -> Sub-Zone -> Sensor` structures. The base case is a node with no children. A maximum depth guard of 32 protects the process from malicious or accidental pathological nesting.

## Dynamic engagement strategy

The chosen research strategy is a **Live Anomaly Spotlight with Diagnostic Drill-Down**. It combines:
- visual salience through severity badges;
- live feedback through SignalR;
- rolling spike detection;
- explicit sensor-disconnect alerts;
- one-click drill-down showing likely cause and recommended next step;
- acknowledgement so resolved alerts fade without disappearing from history.

This is deliberately more substantive than a progress bar and directly targets anomaly recognition and troubleshooting time.
