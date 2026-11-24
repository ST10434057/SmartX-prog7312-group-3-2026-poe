# PROG7312 Part 2 rubric traceability (100 marks)

## 30 — Main menu / integrated operation
`src/SmartX.Client/src/App.tsx`, `pages/HomePage.tsx`, `pages/TelemetryPage.tsx`,
`StreamPage.tsx`. The original Part 1 view remains mounted across navigation; three
pillars are displayed and Part 3 remains disabled. API continues serving all Part 1 routes.

## 15 — FIFO, priority, undo
`src/SmartX.Api/Part2/Services/SmartXEngine.cs` uses `Queue<TelemetryReading>`,
`PriorityQueue<TelemetryReading,(int,long)>`, and `Stack<CommandEvent>`.
`TelemetryPumpService` consumes the highest-priority waiting packet.
`Part2CollectionsTests` covers priority processing and undo.

## 15 — Lookup dictionaries and chronological history
`SmartXEngine` maintains `Dictionary<string,Device>`, MAC-to-ID dictionary and
`SortedDictionary<DateTimeOffset,List<TelemetryReading>>` per node.
The list at each timestamp prevents sample loss when times collide.

## 10 — Sets
`HashSet<string> _activeErrorKeys` prevents duplicate range/disconnect incidents.
`DuplicateAlertsSuppressed` is exposed to the stream view.

## 30 — Predictive insights
`BuildInsights()` prioritises active faults, moisture-to-pump same-zone suggestions
and observed search/command association counts. UI explains evidence and avoids claiming AI
probabilities. Search events are debounced in `StreamPage.tsx`.

## Submission checks
- Original and added Part 2 xUnit tests pass
- React production build passes
- Both API and client launch without console errors
- HTTP smoke script passes
- GitHub pushes and real commit history exist
- Video shows priority lanes, undo, same-zone insights, and Part 1 preservation
- Operator explains in-memory simulation limits
