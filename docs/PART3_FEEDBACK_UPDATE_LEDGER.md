# Part 3 — Feedback incorporation and change ledger

**Status:** The supplied ZIP contained Part 2 code and documentation, but no actual marked lecturer feedback from Parts 1 and 2. The items below are **implemented improvements driven by the final PoE rubric and code review**, not invented lecturer comments. Replace the feedback placeholders with the exact comments you personally received, including dates and evidence.

| ID | Source | Observed starting point / gap | Change implemented | Evidence | Lecturer feedback? |
|---|---|---|---|---|---|
| P3-01 | Final PoE task + code review | Part 3 menu disabled | Enabled mesh as third interconnected frontend module, state retained via mounted page | `src/SmartX.Client/src/App.tsx`, `pages/HomePage.tsx` | Not supplied |
| P3-02 | Final PoE | No weighted mesh network model | Added graph vertices and weighted undirected edges reflecting original sensors | `Part3/Models/MeshContracts.cs`, `MeshTopologyService.cs` | Not supplied |
| P3-03 | Final PoE | Cannot identify gateway-connected nodes | Added BFS and DFS plus isolated-node counter | `Part3/Algorithms/MeshAlgorithms.cs`, mesh UI | Not supplied |
| P3-04 | Final PoE | No MST optimisation | Added Prim MST, Kruskal independent cross-check and weight overlay | `MeshAlgorithms.cs`, `/api/mesh/algorithm-evidence` | Not supplied |
| P3-05 | Final PoE | No per-node path visualisation | Added Dijkstra route and distinct MST route through live links | `/api/mesh/route/{deviceId}`, `MeshPage.tsx` | Not supplied |
| P3-06 | Final PoE | Missing historical tree index | Added explicit balanced AVL tree, timestamps + unique IDs, bounded retention | `TimestampAvlIndex.cs`, `MeshHistoryService.cs` | Not supplied |
| P3-07 | Integration improvement | History could accidentally be divorced from original ingestion queue | Wired existing processed stream to AVL on `TelemetryPumpService` | `TelemetryPumpService.cs`, history API | Not supplied |
| P3-08 | Simulation | Static diagrams do not demonstrate alternative routes | Added node failure/restore, link editing/reset and recomputation | `MeshTopologyService.cs`, mesh UI | Not supplied |
| P3-09 | Code quality | Need transparent algorithm validation | Added xUnit tests for MST, traversal, paths, offline, AVL properties | `Part3AlgorithmsTests.cs`, `Part3TopologyIntegrationTests.cs` | Not supplied |
| P3-10 | Documentation | Part 2 README described mesh as disabled | Updated full README, rubric mapping, algorithm notes, verification + demo | `README.md`, `docs/PART3_*.md`, final PDF | Not supplied |

## Actual lecturer feedback to complete before submission

| Date | Part | Verbatim feedback / mark | How I addressed it in the code | Commit hash / screenshot / test |
|---|---|---|---|---|
| _(enter actual date)_ | Part 1 | _(paste lecturer's actual comment)_ | _(describe actual change)_ | _(provide evidence)_ |
| _(enter actual date)_ | Part 2 | _(paste lecturer's actual comment)_ | _(describe actual change)_ | _(provide evidence)_ |

**Do not submit these placeholders as if they were lecturer feedback.** If no lecturer comments were received, say so and submit the implemented self-initiated improvements honestly.
