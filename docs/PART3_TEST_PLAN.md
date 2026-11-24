# Smart-X Part 3: acceptance test plan and test evidence

**Build dependencies:** .NET 10 SDK; Node.js 22+; npm; Windows PowerShell 5.1+ for script. Data is simulated; no physical sensors are needed. The baseline ZIP has no installed npm packages and no compiled binaries. **Run these tests yourself before recording a demo or submitting.**

## Automated build and xUnit suite

```powershell
# From the folder containing SmartX.sln
dotnet --version
dotnet restore SmartX.sln
dotnet build SmartX.sln -c Release
dotnet test tests/SmartX.Api.Tests/SmartX.Api.Tests.csproj -c Release --logger "console;verbosity=normal"
cd src/SmartX.Client
npm ci
npm run build
cd ../..
```

Expected outcome only if the project builds: all existing Part 1/2 tests and added Part 3 tests pass; no TypeScript errors. **Log actual outcomes; do not infer pass from the test names.**

## Automated HTTP smoke test

Start the API in terminal 1:

```powershell
dotnet run --project src/SmartX.Api/SmartX.Api.csproj --urls http://localhost:5088
```

In terminal 2 (project root):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/smoke_mesh.ps1
```

The script checks: health; registered graph; links; both route algorithms; Prim/Kruskal agreement; AVL history response; simulated node failure; no-route status; restoration.

## Manual UI acceptance checklist

| ID | Test | Steps | Expected | Actual result (fill in) |
|---|---|---|---|---|
| UI-01 | 3 pillars | Open Overview then tabs 01, 02, 03 repeatedly | No crashes; all modules remain available | Not yet run |
| UI-02 | Graph data | Open Mesh page | Nodes and links render from `/api/mesh/overview`; counters populated | Not yet run |
| UI-03 | MAC lookup | Type part of original sensor MAC in Device explorer | Matching device remains visible and selectable | Not yet run |
| UI-04 | BFS / DFS | Inspect traversal panels and route | Gateway first, reachable nodes listed | Not yet run |
| UI-05 | MST | Toggle Overlay MST | MST edges violet; total weight matches Prim | Not yet run |
| UI-06 | Dijkstra | Click a device and choose Dijkstra | Aqua route, hop count, lowest total link weight | Not yet run |
| UI-07 | MST path | Switch to Prim/MST | Highlight follows tree; route may differ from Dijkstra | Not yet run |
| UI-08 | Failure / healing | Simulate failure on sensor; select another; restore | Failed node grey; routes recomputed; restored routes return | Not yet run |
| UI-09 | Link editing | Set two distinct sensors and new weight; save/remove | Link changes, MST/paths recalculate | Not yet run |
| UI-10 | Reset | Click Reset demo network | Seed edges restored and all forced-offline overrides cleared | Not yet run |
| UI-11 | History | Wait for simulator then select sensor and query | Actual processed readings; tree count/height/visits shown | Not yet run |
| UI-12 | Filter window | Change From/To | Returned readings respect inclusive time filter | Not yet run |
| UI-13 | Invalid range | Set From later than To | Clear API error without a crash | Not yet run |
| UI-14 | Original modules | Register a sensor in 01; command in 02; view node in 03 | Original GUID preserved and reflected on graph | Not yet run |
| UI-15 | Mobile viewport | Resize to ~375px | Responsive panels, no clipped functional controls | Not yet run |

## Unit-test cases implemented

- Both MST algorithms agree on expected known graph weight.
- BFS and DFS visit exactly the live component once.
- Dijkstra returns expected weighted optimal path and edge sequence.
- If a relay goes offline, Dijkstra reroutes around it.
- A disconnected target returns explicit `found:false`.
- The MST route uses only edges belonging to the Prim tree.
- AVL retains two different reading IDs at identical timestamps and suppresses duplicate IDs.
- AVL keeps the latest 500 out of 1,000 inserted packets within height bound and prunes subtrees during a narrow query.
- Reversed time ranges are rejected, not silently misinterpreted.
- Integration tests prove original GUID/MAC preservation, simulated fault recovery, user-created isolation/reset, and newly registered device discovery.

## Evidence record

| Command / scenario | Date run | Pass / fail | Link to screenshot or console log |
|---|---|---|---|
| `dotnet build SmartX.sln -c Release` | — | Not run in authoring environment | — |
| `dotnet test ...` | — | Not run in authoring environment | — |
| `npm run build` | — | Not run in authoring environment | — |
| `scripts/smoke_mesh.ps1` | — | Not run in authoring environment | — |
| UI checks | — | Not run in authoring environment | — |

The programming source was authored offline where .NET was unavailable and dependency installation blocked; do not represent this checklist as verified execution evidence.
