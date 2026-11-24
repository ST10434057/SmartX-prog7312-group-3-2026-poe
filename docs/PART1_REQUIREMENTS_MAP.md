# PROG7312 Part 1 — Requirement Map

This file maps the assessment brief to the implementation so the marker can find each feature quickly.

| Brief / rubric requirement | Implementation |
|---|---|
| Startup interface with three pillars | `src/SmartX.Client/src/pages/HomePage.tsx` — Pillar 1 active, Pillars 2 and 3 visibly disabled |
| .NET API integration | `src/SmartX.Api/Program.cs` and `src/SmartX.Client/src/api/client.ts` |
| Sensor MAC/unique ID, location, category | `SensorProfile.cs`, `SensorRegistry.cs`, `SensorRegistrationForm.tsx` |
| Strongly typed generic wrapper | `Models/TelemetryPacket.cs`, typed float/int/bool endpoints in `Program.cs`, `TelemetrySeries<T>` |
| Operator overloading | `Models/SmartMeterReading.cs`; demo endpoint `/api/operator-demo`; UI `OperatorDemo.tsx` |
| Jagged/multi-dimensional arrays then List<T> | `TelemetryBatchBuffer.cs`; endpoint `/api/batches/analyze`; UI `BatchLoadTester.tsx` |
| Heavy mock data seeding | `TelemetrySeeder.cs`; endpoint `/api/seed`; "Seed 1,000 packets" button |
| Recursive validation | `DeploymentValidator.cs`; `DeploymentNode.cs`; UI `DeploymentValidatorPanel.tsx` |
| Media/log/config/photo upload | `AttachmentService.cs`; multipart endpoints in `Program.cs`; `AttachmentUploader.tsx` |
| Optimised upload + encryption | Async multipart reading, strict size/extension limits, AES-CBC encryption + HMAC authentication at rest |
| Dynamic research engagement feature | `AnomalyService.cs`, `DisconnectMonitor.cs`, SignalR hub, `AnomalySpotlight.tsx` |
| Spot anomalous spikes/disconnects | Threshold + rolling deviation rules, disconnect monitor, severity cues and diagnostic drill-down |
| Clean feedback loops / responsive UI | `styles.css`, API status badges, live/polling status, form feedback, responsive breakpoints |
| Generic collections | `TelemetrySeries<T>`, `List<T>`, typed repositories, list transfer from jagged arrays |
| README / setup | root `README.md` |
| Docker | API and client Dockerfiles + root `docker-compose.yml` |
| Automated tests | `tests/SmartX.Api.Tests` |

## Important architecture note

Part 1 intentionally leaves **Real-Time Command Stream and History** and **Network Topology and Mesh Routing** disabled, because the brief explicitly reserves them for Part 2 and the final PoE.

## Additional implementation details

| Implementation detail | How it is handled |
|---|---|
| Mixed telemetry units can make a graph misleading | `TelemetryPage.tsx` filters the visual trend to one device + metric and displays its unit/threshold |
| Reverse chronological API data could draw the graph backwards | `TelemetrySparkline.tsx` explicitly sorts oldest → newest before drawing |
| Alert drill-down should support actual troubleshooting | `AnomalySpotlight.tsx` loads `/api/telemetry/device/{deviceId}` context for the selected anomaly |
| High-throughput bounded storage should not shift a large list on every ingest | `TelemetrySeries<T>` now uses an O(1) circular buffer custom collection |
| Mock load proof should remain repeatable during marking | `TelemetrySeeder` assigns a unique seed-run number to generated device IDs |
| Upload metadata should not trust user-controlled MIME values | `AttachmentService` maps approved extensions to server-controlled content types |
