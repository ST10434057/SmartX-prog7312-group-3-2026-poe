# Part 2 — original project integration and test plan

## Files kept from Part 1
`src/SmartX.Api/Models/*`, `Services/AnomalyService.cs`, `SensorRegistry.cs`,
`TelemetryRepository.cs`, encrypted attachment services, original `Program.cs` routes,
`pages/TelemetryPage.tsx`, UI components, original tests, original Docker config and research docs.

## Files added
`src/SmartX.Api/Part2/Models/Contracts.cs`, `Part2/Services/*.cs`, `StreamPage.tsx`,
`streamApi.ts`, `streamStyles.css`, `Part2CollectionsTests.cs`, this report, helper scripts and CI.

## Architecture
```
ESP32 simulator / manual Part 1 input
       |  POST /api/telemetry/{float,int,bool}
       v
Part 1 validation and typed telemetry + AnomalyService -> original telemetry UI
       |
       +-> Part 2 shared GUID dictionary, Queue / PriorityQueue
                        |
                        v
                   async processor
                        |
                        +-> timestamp-sorted history + fault HashSet
                        +-> live command panel / LIFO undo
                        +-> threshold + search/command insights
```

## Manual verification
1. `dotnet restore SmartX.sln`
2. `dotnet build SmartX.sln -c Release`
3. `dotnet test tests/SmartX.Api.Tests/SmartX.Api.Tests.csproj -c Release`
4. `cd src/SmartX.Client; npm ci; npm run build`
5. Run API with `dotnet run --project src/SmartX.Api/SmartX.Api.csproj --urls http://localhost:5088`.
6. In another terminal run `cd src/SmartX.Client; npm run dev`.
7. Open `http://localhost:5173`; verify 6 shared demo sensors and two active modules.
8. Execute `powershell -ExecutionPolicy Bypass -File scripts/smoke_api.ps1` from the root.
9. Issue duplicate disconnects and verify unique count remains unchanged.
10. Use the original Part 1 sensor registration and uploads, then return to command stream
    and verify newly registered sensors are present there too.
11. Repeat a query-to-pump-command flow twice; show count-based recommendation.
12. Record a short demonstration and capture passing `dotnet test`/React build outputs.

## Known honest limits
The tool execution environment used to prepare this merge does not include the .NET 10 SDK
and cannot install the platform-specific Rollup optional binary; C# compilation and Vite
production bundling must be verified on Windows. React TypeScript type-checking was
performed with the original project's bundled TypeScript dependency. The application is
in-memory simulation, not a real safety-rated actuator controller.
