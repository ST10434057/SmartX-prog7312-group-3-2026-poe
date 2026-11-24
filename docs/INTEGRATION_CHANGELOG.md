# Integration change log — supplied original SmartX.zip

- Retained the actual uploaded Part 1 API source, original React dashboard, services, and tests.
- Added Part 2 engine as a separate namespace to avoid clashing with Part 1 models.
- Introduced one shared sensor registry keyed by the original GUIDs, with MAC lookups.
- Routed accepted Part 1 float, int and bool HTTP telemetry to the Part 2 FIFO/priority engine.
- Added simulated HTTP traffic entering the original typed endpoints for both dashboards.
- Added real LIFO command undo, deduplicated fault handling, timestamp-sorted histories.
- Added deterministic same-zone anomaly recommendations and operator search/command history.
- Added active Part 2 frontend view while preserving the original Part 1 component state.
- Added integrated xUnit tests, Windows scripts, smoke test and GitHub Actions verification.
- Kept Part 3 mesh routing disabled until the final PoE.
- No lecturer feedback has been supplied; this is an engineering update log, not an invented feedback record.
