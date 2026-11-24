# Part 3 short demonstration / YouTube narration script (approx. 5–7 minutes of material)

**Before recording:** run `VERIFY_SMARTX_WINDOWS.bat`, start Smart-X, ensure no other audio is playing, and run `scripts/smoke_mesh.ps1`. Use your actual test results, not the intended outcomes below.

**0. Opening + integration**  
"This is Smart-X, my PROG7312 full Portfolio of Evidence. I kept the original Part 1 data ingestion gateway and Part 2 command history and added Part 3 mesh topology and routing in the same .NET 10 API and React application. I can switch between all three sections without restarting the system."

**1. Part 1 proof**  
Open Pillar 01. "These are the same registered IoT sensors and their MAC addresses. They send strongly typed float, integer or boolean packets to the API. The dashboard also supports anomalies and device logging."

**2. Part 2 proof**  
Open Pillar 02. "This preserves the Part 2 queues and critical priority handling, the undo stack for commands, the dictionaries for lookup and the distinct alert logic." Briefly display devices and history.

**3. Part 3 graph (main)**  
Open Pillar 03. "The mesh graph is generated from the same registered devices; I did not create a second sensor registry. Each vertex is an ESP32-style node and each connection is a weighted undirected edge. These link costs are simulated values, not real radio energy. Here is our central gateway, the sensor locations and the current network links."

**4. BFS / DFS**  
Point to the traversal panels. "I implemented breadth-first and depth-first traversal using queue and stack data structures. BFS from the gateway determines which nodes can still reach the network, especially after a failure."

**5. MST and shortest route**  
Toggle purple overlay and choose a node. "Prim's algorithm uses a priority queue to build a minimum spanning tree. I also independently calculate the MST with Kruskal and verify the total tree cost. A minimum spanning tree reduces the total weight of the connected network, but it does not always give the shortest individual sensor route. That is why I also added Dijkstra's weighted shortest path and show the actual sequence of hops on screen." Toggle algorithm and describe observed difference or similarity without inventing one.

**6. Failure and rerouting**  
Choose a non-gateway sensor and press Simulate node failure. "This educational simulation removes the node and adjacent links from active routing. The reachability count and paths are recalculated. If another path exists, traffic can route around the failed vertex. I can restore the node or edit a wireless link. This demo does not disable physical hardware." Demonstrate reset.

**7. AVL history and code**  
Scroll to history. "All historical readings here come from Part 2's actual processed telemetry stream. I implemented a custom timestamped AVL tree with rotations and a second key for matching timestamps. The date range query avoids scanning the entire history, and this panel shows the index size, tree height and the number of nodes visited." Select a useful time window. Show `TimestampAvlIndex.cs` and `MeshAlgorithms.cs`.

**8. Testing, reporting and finish**  
Open terminal. "I included xUnit algorithm tests for MST agreement, shortest paths, failures, duplicate timestamps, balancing, bounded memory and range filtering, plus an API smoke script and CI workflow." Show actual completed build/test outputs, not unrun assertions. "My documentation explains these structures, their complexity, limitations and how the project could scale with MQTT, persistent time-series storage and observability."

**Submission must also include:** final engineering PDF, complete source, README and a ledger containing **actual** Parts 1/2 feedback. Record your own experience with the project in the personal reflection; the supplied engineering decisions alone are not a substitute.
