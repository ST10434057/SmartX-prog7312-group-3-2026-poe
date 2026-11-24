# Part 3 marking rubric traceability — Smart-X final PoE

The assignment PDF has internal inconsistencies: the task pages allocate **Trees 20 + Graph/MST 30 + documentation/reporting 50**, whereas the detailed rubric later assigns **Tree 30 + Graph/MST 30 + README 10 + completion report 10 + recommendations 10 + feedback log 5 + main menu 5 = 100**. This checklist covers **both** descriptions. Confirm marking allocations with the lecturer; no marks are guaranteed by any mapping.

| Rubric requirement | Concrete implementation | How to demonstrate |
|---|---|---|
| BST/AVL/Red-Black, timestamp range queries | `Part3/Algorithms/TimestampAvlIndex.cs`: rotations, balanced insert, oldest-prune; `Part3/Services/MeshHistoryService.cs` indexes processed stream | Choose sensor, query narrowed From/To; show count, height, nodes visited, readings; run `Part3AlgorithmsTests`, `Part3TopologyIntegrationTests` |
| Graph vertices and weighted mesh edges | `Part3/Algorithms/MeshAlgorithms.cs`, `Part3/Services/MeshTopologyService.cs`, `Part3/Models/MeshContracts.cs` | Open Pillar 3 graph and inspect MAC / ID; use link editor |
| BFS/DFS; connectivity and failed nodes | `MeshAlgorithms.Traverse`, adjacency filters offline nodes; `/api/mesh/traverse` | Show BFS / DFS lists; simulate failure and examine unreachable counters |
| Prim/Kruskal MST | `MeshAlgorithms.Prim` and `.Kruskal`, API cost cross-check | Toggle violet MST overlay; compare two costs in Topology lab |
| Actual path routing to central gateway | `MeshAlgorithms.Route`, Dijkstra and MST path; `/api/mesh/route/{id}` | Click 2 sensors, compare route cost and hop sequence |
| Historical telemetry in UI | `MeshPage.tsx`, `meshApi.ts`, `meshStyles.css` | Demonstrate selected sensor time-range query and line plot |
| Integrated menu and old modules still operational | `App.tsx`, `pages/HomePage.tsx`, original Part 1/2 routes and services | Open 01, 02, 03 repeatedly and show persistent state |
| Detailed README + data structures + code examples | root `README.md`, `docs/PART3_ENGINEERING_NOTES.md` | Show snippets, Big-O, memory limits and setup commands |
| Comprehensive project completion report | `docs/SmartX_Part3_Completion_Report.docx`, `docs/PART3_ENGINEERING_NOTES.md` | Show architecture, challenges, limits, comparison and testing disclaimers |
| Recommendations + rationale | Completion report / engineering notes | Explain MQTT, PostgreSQL/TimescaleDB, OpenTelemetry and GitHub Actions |
| Feedback-based update log | `docs/PART3_FEEDBACK_UPDATE_LEDGER.md` | Substitute actual lecturer comments and evidence before submission |
| GitHub source + commits | This source archive can be pushed; `.github/workflows/build.yml` checks .NET + React | Commit code progressively in student's own repo; confirm >20 / ideally 25+ genuine commits |
| Demo video / slides | `docs/PART3_DEMO_SCRIPT.md` | Record real app; do not substitute code screenshots for working behavior |

**Verification status:** TypeScript/TSX parsed without syntax errors using locally installed TypeScript. Full .NET/React build and xUnit/HTTP tests were not executable in the authoring environment; run the included commands and record actual results.
