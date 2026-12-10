# Smart-X IoT Operations Lab

Smart-X combines an ASP.NET Core API with a React dashboard for monitoring simulated IoT devices. The lab follows a sensor reading from ingestion through validation, command processing and network topology analysis.

| Module | What it demonstrates |
| --- | --- |
| Sensor ingestion | Typed telemetry, validation, anomaly detection and live updates over SignalR |
| Command stream | FIFO and priority queues, command undo and per-device event history |
| Network topology | BFS and DFS reachability, Dijkstra shortest paths, Prim and Kruskal spanning trees, and time-window queries over an AVL index |

## Run the integrated application

Use the .NET 10 SDK and Node.js 22. Start the API from the repository root.

```bash
dotnet run --project src/SmartX.Api -- --urls http://localhost:5088
```

In a second terminal, start the frontend.

```bash
cd src/SmartX.Client
npm ci
npm run dev
```

Open [the dashboard](http://localhost:5173). Register a sensor or use the built-in simulation, then follow its telemetry, command history and network route. From the repository root, run `dotnet test SmartX.sln -c Release` to exercise the .NET test suite.

[Architecture](docs/ARCHITECTURE.md) · [Part 3 engineering notes](docs/PART3_ENGINEERING_NOTES.md) · [Demo walkthrough](docs/PART3_DEMO_SCRIPT.md) · [CI workflow](.github/workflows/build.yml)

## Development and assessment notes

## PROG7312 / AAPD7112 — Part 1

This project was developed for Part 1 of the Smart-X IoT PoE.

The aim of this part is to create the first section of the Smart-X system, which focuses on registering IoT devices, receiving telemetry data, validating sensor data and displaying the results on a dashboard.

For this project I used:

- **ASP.NET Core .NET 10 Minimal API** for the backend
- **React + TypeScript + Vite** for the frontend

Only the first Smart-X section is active in Part 1:

- **Sensor Data Ingestion and Telemetry** — implemented
- **Real-Time Command Stream and History** — disabled for Part 2
- **Network Topology and Mesh Routing** — disabled for the final PoE

---

# Main Features

The Part 1 application includes:

- a three-section landing page;
- communication between the React frontend and .NET API;
- sensor registration;
- MAC address or unique device ID support;
- deployment location capture;
- sensor category selection;
- float, integer and boolean telemetry;
- live telemetry display;
- anomaly detection;
- disconnect detection;
- diagnostic anomaly drill-down;
- device configuration, image and log uploads;
- encrypted file storage;
- mock telemetry generation;
- recursive deployment validation;
- jagged arrays and generic lists;
- operator overloading;
- generic telemetry packets;
- SignalR live updates;
- polling fallback;
- API rate limiting;
- CORS restrictions;
- validation and upload type checking;
- automated tests;
- Docker support.

---

# Project Structure

```text
SmartX/
│
├── src/
│   ├── SmartX.Api/
│   └── SmartX.Client/
│
├── tests/
├── docs/
├── samples/
├── scripts/
├── docker-compose.yml
├── SmartX.sln
└── README.md
```

## SmartX.Api

The API handles:

- sensor registration;
- telemetry ingestion;
- validation;
- anomaly detection;
- file uploads;
- telemetry storage;
- SignalR notifications.

## SmartX.Client

The frontend handles:

- the landing page;
- sensor registration forms;
- telemetry charts;
- anomaly warnings;
- diagnostic information;
- file uploads;
- recursive validation tools;
- load testing features.

---

# Requirements

Before running the project, install:

- .NET 10 SDK
- Node.js 22 or newer
- npm
- Git

Check the installed versions with:

```bash
dotnet --version
node --version
npm --version
git --version
```

---

# Running the Project

## 1. Start the API

From the project root:

```bash
cd src/SmartX.Api
dotnet restore
dotnet run --urls http://localhost:5088
```

The API should run on:

```text
http://localhost:5088
```

The health endpoint is:

```text
http://localhost:5088/api/health
```

Keep this terminal open.

## 2. Start the Frontend

Open another terminal:

```bash
cd src/SmartX.Client
npm install
npm run dev
```

Open:

```text
http://localhost:5173
```

---

# Build and Test

## Backend

```bash
dotnet restore SmartX.sln
dotnet build SmartX.sln -c Release
```

## Frontend

```bash
cd src/SmartX.Client
npm install
npm run build
```

## Automated Tests

```bash
dotnet test SmartX.sln -c Release
```

---

# Sensor Registration

Users can register a sensor using:

- MAC address or unique identifier;
- deployment location;
- sensor name;
- sensor category.

The available categories include:

- Environmental;
- Power Consumption;
- Actuator.

This matches the required Smart-X sensor profile information.

---

# Telemetry Ingestion

The system supports different telemetry data types.

Examples:

```text
float  -> soil moisture or temperature
int    -> power wattage
bool   -> valve or switch state
```

The frontend sends telemetry to the .NET API and the latest data is displayed on the dashboard.

---

# Generics

The project uses:

```csharp
TelemetryPacket<T>
```

Examples:

```csharp
TelemetryPacket<float>
TelemetryPacket<int>
TelemetryPacket<bool>
```

This allows the same telemetry packet structure to handle different sensor types while keeping the correct C# value type.

For example:

- moisture can use `float`;
- power usage can use `int`;
- valve state can use `bool`.

This avoids using one general object value for all incoming telemetry.

---

# Operator Overloading

The `SmartMeterReading` type overloads operators so that readings can be combined and compared directly.

Example:

```csharp
var combinedReading = meter1 + meter2;
var difference = meter1 - meter2;
var higherReading = meter1 > meter2;
```

This can be used when Smart-X needs to compare or aggregate readings from smart power meters.

---

# Jagged Arrays and Lists

The application uses a jagged array for raw telemetry batches:

```csharp
float[][]
```

After validation, the readings are transferred into:

```csharp
List<float>
```

This demonstrates the use of advanced arrays and generic collections as required in Part 1.

The application also includes mock telemetry data so that the structures can be tested under a larger load.

---

# Recursion

The application uses recursion to validate nested deployment structures.

Example:

```text
Facility A
└── Zone 1
    └── Sub-Zone B
        └── ESP32 Sensor
```

`DeploymentValidator.ValidateRecursive` moves through the child nodes until it reaches the final node.

The validation includes:

- a base case;
- reporting of invalid nodes;
- a maximum depth.

This allows the system to check whether a sensor has been correctly configured inside its deployment hierarchy.

---

# File and Log Uploads

Files can be attached to a sensor profile.

Supported file examples include:

### Configuration and log files

```text
.txt
.log
.json
.yaml
.yml
.cfg
.conf
```

### Images

```text
.png
.jpg
.jpeg
.webp
```

### Documents

```text
.pdf
```

The default upload limit is **8 MB**.

Uploaded files are given random server-side names instead of using the original file name as a storage path.

Files are also encrypted when stored.

---

# Live Anomaly Spotlight

The main engagement feature used in the dashboard is:

## Live Anomaly Spotlight with Diagnostic Drill-Down

The purpose of this feature is to make abnormal data easier to notice and investigate.

It can highlight problems such as:

- low soil moisture;
- high temperature;
- high power usage;
- hardware fault states;
- disconnected devices.

When the user selects an anomaly, the dashboard displays the affected sensor and its recent readings.

This gives the user more context when troubleshooting the problem.

---

# Anomaly Rules

The following rules are used for demonstration:

| Telemetry | Trigger |
|---|---|
| Soil moisture | Below 20 |
| Temperature | Above 45°C |
| Power wattage | Above 5000 W |
| Fault boolean | `true` |
| Numeric telemetry | Large rolling deviation |
| Device status | No readings for the configured disconnect period |

These rules make it possible to demonstrate abnormal readings during testing.

---

# Live Dashboard Updates

SignalR is used to update the dashboard when telemetry or alerts are received.

A polling fallback is also included if the SignalR connection is unavailable.

This means that users can see changes without manually refreshing the page.

---

# Collections

Recent typed readings are stored using:

```csharp
TelemetrySeries<T>
```

This is a fixed-capacity collection.

Using a capacity limit prevents telemetry history in memory from growing forever while still keeping recent readings available for the dashboard.

---

# Mock Telemetry and Load Testing

The application includes a mock data feature for testing the ingestion process.

The **Seed 1,000 packets** option creates simulated telemetry packets.

This is useful because the assessment allows simulated sensor data and requires the data structures to be tested under load.

---

# User Interface

The interface includes:

- a landing page;
- sensor registration;
- telemetry display;
- anomaly alerts;
- diagnostic information;
- upload controls;
- validation tools;
- testing tools.

The layout is responsive and provides feedback after actions such as:

- registering a sensor;
- sending telemetry;
- uploading a file;
- detecting an anomaly.

---

# API Integration

The React frontend communicates with the .NET backend using API requests.

The backend handles the processing and validation while the frontend handles the user interface.

This keeps the application separated into a client and API layer, which also makes it easier to extend the project in later parts.

---

# Security

The project includes security controls such as:

- input validation;
- CORS restrictions;
- API rate limiting;
- file extension checking;
- server-side MIME checking;
- upload size limits;
- random stored file names;
- encrypted file storage;
- security headers.

Authentication is not included because Part 1 does not require a user account or role system.

For a public production deployment, authentication, authorisation and HTTPS would still need to be configured.

---

# Docker

Docker support is included.

Before using Docker, create an encryption key.

PowerShell:

```powershell
$bytes = New-Object byte[] 64
[Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
[Convert]::ToBase64String($bytes)
```

Create a `.env` file in the root folder:

```text
SMARTX_FILE_KEY_BASE64=<paste-key-here>
```

Do not commit `.env`.

Run:

```bash
docker compose up --build
```

Then open:

```text
Frontend: http://localhost:8080
API:      http://localhost:5088/api/health
```

---

# Testing the Main Part 1 Requirements

## Sensor Registration

1. Open Sensor Data Ingestion and Telemetry.
2. Register a sensor.
3. Enter a unique MAC address or device ID.
4. Enter a deployment location.
5. Select a category.
6. Submit the sensor.

## Generic Telemetry

Send:

- one `float` reading;
- one `int` reading;
- one `bool` reading.

Check that all three are accepted and shown correctly.

## Anomaly Detection

Send:

```text
soil_moisture = 15
```

A critical moisture alert should be created.

Open the alert and view the recent readings and diagnostic information.

## Operator Overloading

Use the smart meter example to:

- add two readings;
- subtract readings;
- compare readings.

## Jagged Arrays

Run the telemetry batch example and check that the raw jagged array is processed and transferred into a `List<float>`.

## Load Test

Run:

```text
Seed 1,000 packets
```

Check that the telemetry count increases.

## Recursive Validation

Test:

```text
Facility -> Zone -> Sub-Zone -> ESP32
```

Then make one nested node invalid and run the validator again.

The system should report the invalid part of the structure.

## File Upload

Upload:

```text
samples/device-config.json
```

Check that the file appears on the sensor profile.

---

# Suggested Demonstration Order

A good Part 1 demonstration order is:

1. show the three-section landing page;
2. show that only Sensor Data Ingestion and Telemetry is active;
3. register a sensor;
4. send float telemetry;
5. send integer telemetry;
6. send boolean telemetry;
7. trigger an anomaly;
8. open the anomaly drill-down;
9. demonstrate operator overloading;
10. demonstrate jagged arrays and `List<T>`;
11. seed 1,000 mock packets;
12. demonstrate recursive deployment validation;
13. upload a configuration or log file;
14. explain the security controls;
15. show that Parts 2 and 3 are disabled.

---

# Part 1 Requirement Summary

| Assessment Requirement | Where it is shown in the project |
|---|---|
| Startup interface | Three Smart-X sections on the landing page |
| Sensor Data Ingestion active | Active Part 1 section |
| Part 2 disabled | Real-Time Command Stream and History |
| Final PoE section disabled | Network Topology and Mesh Routing |
| .NET API | ASP.NET Core .NET 10 Minimal API |
| Frontend | React + TypeScript |
| Device identifier | MAC address / unique ID |
| Deployment location | Sensor registration form |
| Sensor category | Environmental, Power Consumption, Actuator |
| Generics | `TelemetryPacket<T>` |
| Multiple data types | `float`, `int`, `bool` |
| Operator overloading | `SmartMeterReading` |
| Advanced arrays | `float[][]` |
| Generic collection | `List<float>` |
| Recursion | Deployment tree validation |
| File uploads | Multipart sensor attachments |
| Dynamic engagement | Live Anomaly Spotlight |
| Anomaly troubleshooting | Diagnostic drill-down and recent readings |
| Mock data | 1,000 packet seed feature |
| Live updates | SignalR |
| UI feedback | Registration, telemetry, upload and anomaly feedback |
| Security controls | Validation, CORS, rate limiting and file checks |
| Docker | Dockerfiles and Docker Compose |
| Testing | Automated tests included |

---

# Additional Documentation

Extra documentation is available in:

```text
docs/PART1_REQUIREMENTS_MAP.md
docs/ARCHITECTURE.md
docs/API_EXAMPLES.md
docs/SECURITY.md
```

---

# GitHub

Submit the complete project to your own GitHub repository as required by the assessment. Verify the repository URL and commit history before uploading your PoE.

The repository should contain regular commits showing the development of the project and the README must remain in the root of the repository.

---

# Part 1 Status

Completed in Part 1:

```text
Sensor Data Ingestion and Telemetry
```

Intentionally disabled for later parts:

```text
Real-Time Command Stream and History
Network Topology and Mesh Routing
```

These sections will be developed in Part 2 and the final PoE.


---

## Part 2 — integrated real-time operations (2026)

This release **extends the actual Part 1 solution** rather than replacing it. The original API
endpoints, the typed `TelemetryPacket<T>` models, Part 1 anomaly detection, the encrypted
sensor-attachment API, original dashboards, recursion, jagged arrays and xUnit test project remain.

Part 2 adds a command engine under `src/SmartX.Api/Part2/` and a React `StreamPage.tsx` module.
Both pillars share the Part 1 sensor `Guid`s and the original typed `/api/telemetry/float`, `/int`
and `/bool` HTTP receiver. The Part 2 engine receives the same accepted sensor packets into a
`Queue<TelemetryReading>` or `PriorityQueue<...>`. The original Part 1 typed history remains
available immediately, while Part 2 history is updated by a background priority-aware consumer.
The processing history is **in-memory**, intentionally simulation-oriented, and resets on restart.

### Windows quick start

1. Install **.NET 10 SDK** and **Node.js 22 LTS**; run `dotnet --version` and `node --version`.
2. Extract ZIP (do not copy it over the older project without a backup).
3. Run `VERIFY_SMARTX_WINDOWS.bat` from the root folder; it compiles the original solution,
   runs original and new Part 2 xUnit tests, then runs `npm ci` and `npm run build`.
4. Run `START_SMARTX_WINDOWS.bat`; use **http://localhost:5173**. The API is bound to port 5088.
5. Use Overview, **01 Sensor ingestion**, **02 Live command stream**. Mesh routing is intentionally
   disabled until the final PoE.
6. Optional repeatable verification after starting the API:
   `powershell -ExecutionPolicy Bypass -File .\scripts\smoke_api.ps1`.

### How to demonstrate queue priority, undo and predictive actions

1. Use the six pre-registered shared IoT sensor/actuator profiles. The built-in mock ESP32 client
   sends typed packets through the **actual HTTP API**, not by directly mutating the engine.
2. On command stream, inspect **Packets accepted**, **Priority processed**, FIFO and priority depth.
3. Click **Inject critical moisture reading**; the command engine enqueues it into the priority lane.
   The priority worker drains that lane first (assuming packets are waiting in both queues).
4. Select **Pump A**, choose **ON**. Inspect the command log; then **Undo last override** to restore AUTO.
5. Search for **Moisture** and issue a command to the pump in the same zone; repeat twice to provide
   evidence for a **Learned operator workflow** suggestion. Critical moisture creates a separate
   same-zone pump recommendation. These are **deterministic heuristics, not an ML model**.
6. Simulate disconnection twice for the same node: the active `HashSet` retains only one fault,
   with repeat suppression reflected in the incident counter.
7. Compare sensors across the two pillars; they use the same original GUIDs. In the Part 1
   panel, upload a device log and verify its encrypted attachment list as before.

### Data structures and algorithmic reasoning

| Structure | Runtime use | Complexity / notes |
|---|---|---|
| `Queue<TelemetryReading>` | FIFO standard sensor ingress | O(1) enqueue/dequeue (amortised) |
| `PriorityQueue<TelemetryReading,(int,long)>` | Critical threshold alerts jump ahead | O(log n) enqueue/dequeue |
| `Stack<CommandEvent>` | Last-in-first-out command undo | O(1) push/pop |
| `Dictionary<string,Device>` | Shared GUID-indexed device lookup | Expected O(1) lookup |
| `SortedDictionary<DateTimeOffset,List<TelemetryReading>>` | Chronological per-sensor history | O(log n) key operations; preserved timestamp collisions |
| `HashSet<string>` | Deduplicated active disconnect/range faults | Expected O(1) membership |
| `Dictionary<(device,mode,query),int>` | Counts search-to-command associations | Expected O(1) increments |

The priority processor is deliberately not a hard real-time scheduler: a packet currently
being processed cannot be preempted, but new critical events take precedence over pending FIFO
packets. The client polls snapshots as a fallback while also listening to SignalR activity.

### GitHub submission

Commit the extracted directory to **your existing Part 1 repository** using real incremental
commits. Do not fabricate commit history. The brief asks for **20+ meaningful commits** and
penalises missing GitHub use. `.github/workflows/build.yml` tests the integrated solution.

### Security and deployment limitations

This is a classroom simulated IoT command plane, not safe for controlling pumps or electrical
relays in the field. Real-device use would require authenticated operators, per-device credentials,
transport encryption, command audit durability, safety interlocks and physical confirmation.
Part 2 volatile queues/command state do not persist through restarts; that is expected of this
in-memory simulation. See `docs/SECURITY.md` for the original encrypted attachment mechanism.

See `docs/PART2_INTEGRATION_AND_TEST_PLAN.md` and
`docs/PART2_RUBRIC_TRACEABILITY.md` for verification and video steps.

---

# Part 3 - DROP-IN UPDATE (Trees, Graphs and Mesh Routing)

This Part 3 extension is designed as an **in-place upgrade of `SmartX_Integrated_Part2`**.
It retains the original Part 1 sensor ingestion, Part 2 command engine, API URLs and
React layout. Nothing from the original Part 2 README has been deleted.

## Install using the overlay ZIP

1. **Back up** `SmartX_Integrated_Part2` and stop any running Smart-X API or frontend.
2. Place the extracted **`SmartX_Integrated_Part2` folder** from the Part 3 overlay ZIP next to your existing folder, or extract the overlay ZIP in the **parent directory** of your current `SmartX_Integrated_Part2` folder.
3. Windows Explorer: accept **Merge folders** and **Replace files in the destination** when prompted. This overlays only Part 3 additions and required integration changes. Other Part 2 files remain untouched.
4. Double-click `VERIFY_SMARTX_WINDOWS.bat` from the project root. It runs the .NET 10 restore/build/xUnit checks and the React production build.
5. Double-click `START_SMARTX_WINDOWS.bat` to run the backend and frontend. Open **http://localhost:5173**; the API serves **http://localhost:5088**.
6. Open **03 · Mesh topology & routing**, simulate a node failure and restoration, compare shortest/MST paths, edit a link weight and query a telemetry time window.
7. With the API running, invoke `powershell -ExecutionPolicy Bypass -File scripts/smoke_mesh.ps1` from the project root.

**No need to overwrite `node_modules`, `bin`, `obj`, or `App_Data`.** The overlay does not contain generated binaries, attached sensor uploads or the local encrypted-file key. The existing local `App_Data` directory is preserved. Use `npm ci` / `dotnet restore` on your computer when dependencies need rebuilding.

## Implementation map

| Feature | Files |
|---|---|
| Shared Part 1/Part 2/Part 3 API wiring | `src/SmartX.Api/Program.cs` |
| Indexed processed telemetry pipeline | `src/SmartX.Api/Part2/Services/TelemetryPumpService.cs` and `Part3/Services/MeshHistoryService.cs` |
| Weighted graph, BFS, DFS, Prim, Kruskal, Dijkstra | `src/SmartX.Api/Part3/Algorithms/MeshAlgorithms.cs` |
| Custom self-balancing timestamp search tree | `src/SmartX.Api/Part3/Algorithms/TimestampAvlIndex.cs` |
| Live topology management and node failure simulation | `src/SmartX.Api/Part3/Services/MeshTopologyService.cs` |
| Interactive React topology dashboard | `src/SmartX.Client/src/MeshPage.tsx`, `meshApi.ts`, `meshStyles.css` |
| Automated algorithm and integration tests | `tests/SmartX.Api.Tests/Part3*.cs` |
| Completion report in Word | `docs/SmartX_Part3_Completion_Report.docx` |

## Part 3 API

| Method | Route | Description |
|---|---|---|
| GET | `/api/mesh/overview` | Nodes, links, MST, BFS/DFS, reachability |
| GET | `/api/mesh/route/{deviceId}?algorithm=shortest` | Dijkstra shortest route |
| GET | `/api/mesh/route/{deviceId}?algorithm=mst` | Gateway path through Prim tree |
| GET | `/api/mesh/traverse?method=bfs` or `dfs` | Graph traversal |
| GET | `/api/mesh/history/{deviceId}?limit=80` | AVL-backed history query |
| GET | `/api/mesh/algorithm-evidence` | Compare Prim and Kruskal costs |
| POST | `/api/mesh/links` | Add/update a weighted mesh edge |
| DELETE | `/api/mesh/links?from=...&to=...` | Remove an edge |
| POST | `/api/mesh/simulation/offline/{deviceId}` | Simulate a device outage |
| POST | `/api/mesh/simulation/restore/{deviceId}` | Restore simulation status |
| POST | `/api/mesh/simulation/reset` | Restore demonstration network |

The graph uses illustrative **dimensionless weights**, not measured radio energy. Minimum spanning trees minimise total connected-tree weight; Dijkstra minimises an individual route's total weight.

Documentation and grading traceability: `docs/PART3_ENGINEERING_NOTES.md`, `docs/PART3_RUBRIC_TRACEABILITY.md`, `docs/PART3_TEST_PLAN.md`, `docs/PART3_DEMO_SCRIPT.md`, `docs/PART3_FEEDBACK_UPDATE_LEDGER.md`.

**Verification honesty:** the Part 3 changes have been reviewed, but a local .NET 10 SDK and running API are required to confirm C# build and endpoint behavior. Do not present unrun tests as passed. Enter only genuine lecturer feedback in the update ledger. Maintain your own genuine GitHub commit history.
