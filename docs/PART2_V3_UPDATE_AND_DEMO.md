# Part 2 — v3 Operations Lab update

## What's new and why

This incremental update is made for the *existing integrated Part 1 + Part 2* Smart-X source. It is **not** a replacement for the Part 1 gateway.

| Improvement | How it helps with the rubric |
|---|---|
| Operations lab with critical / disconnect / restore scenarios | Makes queue priority and real device states visible and repeatable for a video demo |
| Incident lifecycle journal with OPENED and RESOLVED entries | Shows the `HashSet<string>` for unique live alerts without losing resolved incident evidence |
| Out-of-order event-time protection | Priority packets can overtake FIFO without older data incorrectly reverting current device health |
| Current undo-stack depth on the button and diagnostic strip | Makes the `Stack<CommandEvent>` behaviour visible to the operator |
| Per-device 20/60/120 sample history selection | Demonstrates timestamp-sorted `SortedDictionary<DateTimeOffset, ...>` queries |
| CSV export of selected device telemetry | Provides audit evidence without introducing a new spreadsheet dependency |
| Freeze/resume display | Provides time to explain a critical event while background ingestion continues |
| New xUnit tests and an HTTP smoke test | Explicit checks for priority, deduplication, incident resolution and command undo |

## Installation: drag-and-drop overlay (backup first)

1. **STOP** the running Smart-X API and Vite frontend windows (`Ctrl+C` in each terminal).
2. Copy your existing integrated project folder (`SmartX_Integrated_Part2`) to a safe backup folder (for example `SmartX_Integrated_Part2_BEFORE_V3`).
3. Extract the provided *overlay* ZIP. Inside it is `SmartX_Integrated_Part2` containing **only updated files**.
4. Open that extracted `SmartX_Integrated_Part2` folder, select its files and folders (`Ctrl+A`), and copy (`Ctrl+C`).
5. Open your existing *working* `SmartX_Integrated_Part2` folder (the one with `SmartX.sln` in it), paste (`Ctrl+V`) and **Replace files in destination** when asked.
6. Confirm that `SmartX.sln` remains in the project root. The expected file is `src/SmartX.Client/src/StreamPage.tsx` — **not** a nested folder such as `SmartX_Integrated_Part2/SmartX_Integrated_Part2/src/...`.
7. Run `VERIFY_SMARTX_WINDOWS.bat` and resolve any failures before recording or committing.
8. Launch `START_SMARTX_WINDOWS.bat`; browse to <http://localhost:5173>.
9. From the project root, with the API running, use: `powershell -ExecutionPolicy Bypass -File .\scripts\check_upgrade_v3.ps1`.

Undo / rollback: stop Smart-X, move aside the upgraded folder, and restore the backup. **Do not overwrite the backup with the update**.

## Video demonstration (60–90 seconds for the new functionality)

1. Navigate to **02 Live command stream**. Say: “The Operations Lab provides repeatable API-backed IoT scenarios for testing priority handling and fault recovery.”
2. Click **⚡ Critical moisture**. Show **Priority processed** and scroll to **Incident lifecycle journal**. Say: “Critical telemetry uses the priority queue. The journal retains the OPENED event even after a later healthy reading clears the active fault.”
3. Select a node such as **Pump A · Relay**, then click **⛔ Disconnect selected** followed by the same action again. Point to **duplicate warnings suppressed**. Say: “The active HashSet stores one unique fault key; repeated disconnect attempts are not new incidents.”
4. Click **✓ Restore heartbeat** and show the RESOLVED journal transition. Say: “A simulated recovery closes the active incident but does not erase the historical evidence.”
5. On the selected node, choose **Last 20**, then **↓ Export CSV** (use a moisture sensor for numeric telemetry). Say: “History is read in chronological order from the timestamp-sorted dictionary and can be exported for investigation.”
6. Issue an ON/OFF command and show **Undo last override (1)**; click it. Say: “The stack tracks reversible commands, and Undo restores the last previous state.”
7. Click **⏸ Freeze display**, explain the event, then **▶ Resume live view**. Say: “This only pauses the visual snapshot, not the incoming HTTP telemetry.”

## Notes and limits

- All alert and command records are **in-memory simulation state** and reset when the API restarts. The “journal” is a *session* journal, **not** a database, and is bounded to 300 transitions server-side and 80 in the dashboard snapshot.
- Manual simulated heartbeat does not control or contact physical devices. Real-world IoT deployment would need authentication, TLS, device credentials and safety interlocks.
- New event-time protection prevents an older FIFO event from clearing a newer critical reading when priority processing overtakes the FIFO queue.
- The UI CSV feature uses built-in browser APIs; it exports only the currently loaded readings (20/60/120).
- If your Vite/React build fails, send the **actual console error output**; the package must compile on your Windows machine before submission.
