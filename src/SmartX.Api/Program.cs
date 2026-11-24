using IngestTelemetryRequest = SmartX.Api.Part2.Models.IngestTelemetryRequest;
using SearchRequest = SmartX.Api.Part2.Models.SearchRequest;
using CommandRequest = SmartX.Api.Part2.Models.CommandRequest;
using SmartX.Api.Part2.Services;
using SmartX.Api.Part3.Services;
using SmartX.Api.Part3.Models;
using SmartX.Api.Part3.Algorithms;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using SmartX.Api.Hubs;
using SmartX.Api.Models;
using SmartX.Api.Options;
using SmartX.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<SmartXOptions>(builder.Configuration.GetSection("SmartX"));
var configuredStage = Math.Clamp(builder.Configuration.GetValue<int?>("SmartX:Stage") ?? 10, 1, 10);
var configuredUploadLimit = builder.Configuration.GetValue<long?>("SmartX:MaxUploadBytes") ?? 8 * 1024 * 1024;
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = configuredUploadLimit + (512 * 1024));
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = configuredUploadLimit + (512 * 1024));
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.MaxDepth = 40;
});

builder.Services.AddProblemDetails();
builder.Services.AddSignalR();
builder.Services.AddCors(options =>
{
    options.AddPolicy("smartx-client", policy =>
    {
        var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://localhost:8080"];
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
    });
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("api", limiter =>
    {
        limiter.PermitLimit = 240;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 20;
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});

builder.Services.AddSingleton<SensorRegistry>();
builder.Services.AddSingleton<TelemetryRepository>();
builder.Services.AddSingleton<TelemetryBatchBuffer>();
builder.Services.AddSingleton<DeploymentValidator>();
builder.Services.AddSingleton<AnomalyService>();
builder.Services.AddSingleton<FileKeyProvider>();
builder.Services.AddSingleton<FileEncryptionService>();
builder.Services.AddSingleton<AttachmentService>();
builder.Services.AddSingleton<TelemetrySeeder>();
builder.Services.AddSingleton<SmartXEngine>();
builder.Services.AddSingleton<MeshTopologyService>();
builder.Services.AddSingleton<MeshHistoryService>();
builder.Services.AddHostedService<TelemetryPumpService>();
builder.Services.AddHostedService<HeartbeatMonitorService>();
builder.Services.AddHostedService<MockEsp32Service>();
builder.Services.AddHostedService<DisconnectMonitor>();

var app = builder.Build();
// Seed six linked demo profiles through the ORIGINAL Part 1 registry; the Part 2
// engine mirrors those same GUIDs. Operator-created sensors are synced on demand.
var part1Registry = app.Services.GetRequiredService<SensorRegistry>();
var commandEngine = app.Services.GetRequiredService<SmartXEngine>();
var demoNodes = new (string Name, string Mac, string Location, SensorCategory Category)[]
{
    ("Hydroponics A · Moisture", "02:53:4D:41:01:0B", "Farm A / Bay 1", SensorCategory.Environmental),
    ("Pump A · Relay", "02:53:4D:41:02:16", "Farm A / Bay 1", SensorCategory.Actuator),
    ("Hydroponics B · Moisture", "02:53:4D:41:03:21", "Farm A / Bay 2", SensorCategory.Environmental),
    ("Pump B · Relay", "02:53:4D:41:04:2C", "Farm A / Bay 2", SensorCategory.Actuator),
    ("Main Meter · Load", "02:53:4D:41:05:37", "Grid / Main", SensorCategory.PowerConsumption),
    ("Greenhouse · Temperature", "02:53:4D:41:06:42", "Farm A / Bay 1", SensorCategory.Environmental)
};
foreach (var demo in demoNodes)
    part1Registry.TryRegister(new SensorRegistrationRequest(demo.Mac, demo.Name, demo.Location, demo.Category), out _, out _);
commandEngine.EnsureRegistry(part1Registry);
foreach (var profile in part1Registry.GetAll())
    if (profile.DisplayName.Contains("Temperature", StringComparison.OrdinalIgnoreCase))
        commandEngine.UpdateSignal(profile.Id.ToString(), "temperature", "°C");
app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";
    await next();
});
app.UseCors("smartx-client");
app.UseRateLimiter();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", service = "Smart-X API", stage = configuredStage, utc = DateTimeOffset.UtcNow }))
    .AllowAnonymous();
app.MapGet("/api/meta", () => Results.Ok(new
{
    name = "Smart-X Data Ingestion and Validation Gateway",
    stage = configuredStage,
    pillars = new[]
    {
        new { key = "ingestion", name = "Sensor Data Ingestion and Telemetry", enabled = true },
        new { key = "stream", name = "Real-Time Command Stream and History", enabled = true },
        new { key = "mesh", name = "Network Topology and Mesh Routing", enabled = true }
    }
}));

if (configuredStage >= 2)
{
    var sensors = app.MapGroup("/api/sensors").RequireRateLimiting("api");
    sensors.MapGet("/", (SensorRegistry registry, SmartXEngine engine) => { engine.EnsureRegistry(registry); return Results.Ok(registry.GetAll()); });
    sensors.MapGet("/{id:guid}", (Guid id, SensorRegistry registry) => registry.Get(id) is { } sensor ? Results.Ok(sensor) : Results.NotFound());
    sensors.MapPost("/", (SensorRegistrationRequest request, SensorRegistry registry, SmartXEngine engine) =>
    {
        if (!registry.TryRegister(request, out var sensor, out var error))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["sensor"] = [error ?? "Sensor registration failed."] });
        engine.EnsureSensor(sensor!);
        return Results.Created($"/api/sensors/{sensor!.Id}", sensor);
    });
    sensors.MapDelete("/{id:guid}", (Guid id, SensorRegistry registry, SmartXEngine engine) =>
    {
        if (!registry.Remove(id)) return Results.NotFound();
        engine.Unregister(id.ToString());
        return Results.NoContent();
    });
}

if (configuredStage >= 3)
{
    var telemetry = app.MapGroup("/api/telemetry").RequireRateLimiting("api");

    telemetry.MapGet("/recent", (int? limit, TelemetryRepository repository) => Results.Ok(repository.GetRecent(limit ?? 100)));

    telemetry.MapGet("/device/{deviceId:guid}", (Guid deviceId, string? metric, int? limit, SensorRegistry registry, TelemetryRepository repository) =>
    {
        if (registry.Get(deviceId) is null) return Results.NotFound();
        return Results.Ok(repository.GetForDevice(deviceId, metric, limit ?? 50));
    });

    telemetry.MapPost("/float", async (TelemetryPacket<float> packet, SensorRegistry registry, TelemetryRepository repository, AnomalyService anomalies, SmartXEngine engine, IHubContext<TelemetryHub> hub) =>
    {
        var validation = ValidateTelemetry(packet.DeviceId, packet.Metric, packet.Unit, packet.Timestamp, registry);
        if (validation.Error is not null) return validation.Error;
        engine.EnsureSensor(validation.Sensor!);
        engine.UpdateSignal(packet.DeviceId.ToString(), packet.Metric, packet.Unit);
        var streamPacket = new IngestTelemetryRequest(packet.DeviceId.ToString(),
            JsonSerializer.SerializeToElement(packet.Value), packet.Timestamp, "part1-typed-api");
        var queued = engine.Ingest(streamPacket);
        if (!queued.Ok) return queued.Error.StartsWith("Queue is", StringComparison.Ordinal)
            ? Results.StatusCode(StatusCodes.Status429TooManyRequests)
            : Results.BadRequest(new { error = queued.Error });
        repository.Add(packet);
        registry.Touch(packet.DeviceId, packet.Timestamp);
        anomalies.MarkConnected(packet.DeviceId);
        var anomaly = anomalies.Evaluate(validation.Sensor!, packet);
        if (configuredStage >= 8)
        {
            await hub.Clients.All.SendAsync("telemetryReceived", ToFloatView(packet));
            if (anomaly is not null) await hub.Clients.All.SendAsync("anomalyRaised", anomaly);
        }
        return Results.Accepted(value: new { accepted = true, anomaly });
    });

    telemetry.MapPost("/int", async (TelemetryPacket<int> packet, SensorRegistry registry, TelemetryRepository repository, AnomalyService anomalies, SmartXEngine engine, IHubContext<TelemetryHub> hub) =>
    {
        var validation = ValidateTelemetry(packet.DeviceId, packet.Metric, packet.Unit, packet.Timestamp, registry);
        if (validation.Error is not null) return validation.Error;
        engine.EnsureSensor(validation.Sensor!);
        engine.UpdateSignal(packet.DeviceId.ToString(), packet.Metric, packet.Unit);
        var streamPacket = new IngestTelemetryRequest(packet.DeviceId.ToString(),
            JsonSerializer.SerializeToElement(packet.Value), packet.Timestamp, "part1-typed-api");
        var queued = engine.Ingest(streamPacket);
        if (!queued.Ok) return queued.Error.StartsWith("Queue is", StringComparison.Ordinal)
            ? Results.StatusCode(StatusCodes.Status429TooManyRequests)
            : Results.BadRequest(new { error = queued.Error });
        repository.Add(packet);
        registry.Touch(packet.DeviceId, packet.Timestamp);
        anomalies.MarkConnected(packet.DeviceId);
        var anomaly = anomalies.Evaluate(validation.Sensor!, packet);
        if (configuredStage >= 8)
        {
            await hub.Clients.All.SendAsync("telemetryReceived", ToIntView(packet));
            if (anomaly is not null) await hub.Clients.All.SendAsync("anomalyRaised", anomaly);
        }
        return Results.Accepted(value: new { accepted = true, anomaly });
    });

    telemetry.MapPost("/bool", async (TelemetryPacket<bool> packet, SensorRegistry registry, TelemetryRepository repository, AnomalyService anomalies, SmartXEngine engine, IHubContext<TelemetryHub> hub) =>
    {
        var validation = ValidateTelemetry(packet.DeviceId, packet.Metric, packet.Unit, packet.Timestamp, registry);
        if (validation.Error is not null) return validation.Error;
        engine.EnsureSensor(validation.Sensor!);
        engine.UpdateSignal(packet.DeviceId.ToString(), packet.Metric, packet.Unit);
        var streamPacket = new IngestTelemetryRequest(packet.DeviceId.ToString(),
            JsonSerializer.SerializeToElement(packet.Value), packet.Timestamp, "part1-typed-api");
        var queued = engine.Ingest(streamPacket);
        if (!queued.Ok) return queued.Error.StartsWith("Queue is", StringComparison.Ordinal)
            ? Results.StatusCode(StatusCodes.Status429TooManyRequests)
            : Results.BadRequest(new { error = queued.Error });
        repository.Add(packet);
        registry.Touch(packet.DeviceId, packet.Timestamp);
        anomalies.MarkConnected(packet.DeviceId);
        var anomaly = anomalies.Evaluate(validation.Sensor!, packet);
        if (configuredStage >= 8)
        {
            await hub.Clients.All.SendAsync("telemetryReceived", ToBoolView(packet));
            if (anomaly is not null) await hub.Clients.All.SendAsync("anomalyRaised", anomaly);
        }
        return Results.Accepted(value: new { accepted = true, anomaly });
    });
}

if (configuredStage >= 4)
{
    app.MapPost("/api/operator-demo", (MeterOperatorDemoRequest request) =>
    {
        if (request.Meter1Watts is < 0 or > 100_000 || request.Meter2Watts is < 0 or > 100_000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["watts"] = ["Meter values must be between 0 and 100,000 W."] });
        var meter1 = new SmartMeterReading("Meter 1", request.Meter1Watts);
        var meter2 = new SmartMeterReading("Meter 2", request.Meter2Watts);
        var aggregate = meter1 + meter2;
        var delta = meter1 - meter2;
        return Results.Ok(new { meter1, meter2, aggregate, delta, meter1Higher = meter1 > meter2 });
    }).RequireRateLimiting("api");
}

if (configuredStage >= 5)
{
    app.MapPost("/api/batches/analyze", (float[][] batches, TelemetryBatchBuffer buffer) =>
    {
        try { return Results.Ok(buffer.AnalyzeAndTransfer(batches)); }
        catch (ArgumentException ex) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["batches"] = [ex.Message] }); }
        catch (OverflowException) { return Results.ValidationProblem(new Dictionary<string, string[]> { ["batches"] = ["The telemetry batch is too large."] }); }
    }).RequireRateLimiting("api");

    app.MapPost("/api/seed", (int? devices, int? readingsPerDevice, TelemetrySeeder seeder, SensorRegistry registry, SmartXEngine engine) =>
    {
        var result = seeder.Seed(devices ?? 30, readingsPerDevice ?? 20);
        engine.EnsureRegistry(registry);
        return Results.Ok(result);
    })
        .RequireRateLimiting("api");
}

if (configuredStage >= 6)
{
    app.MapPost("/api/deployment/validate", (DeploymentNode root, DeploymentValidator validator) => Results.Ok(validator.Validate(root)))
        .RequireRateLimiting("api");
}

if (configuredStage >= 7)
{
    var attachments = app.MapGroup("/api/sensors/{sensorId:guid}/attachments").RequireRateLimiting("api");
    attachments.MapGet("/", (Guid sensorId, SensorRegistry registry, AttachmentService service) =>
        registry.Get(sensorId) is null ? Results.NotFound() : Results.Ok(service.ForSensor(sensorId)));

    attachments.MapPost("/", async (Guid sensorId, HttpRequest request, SensorRegistry registry, AttachmentService service, CancellationToken cancellationToken) =>
    {
        if (registry.Get(sensorId) is null) return Results.NotFound();
        if (!request.HasFormContentType) return Results.BadRequest(new { error = "multipart/form-data is required." });
        var form = await request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (file is null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["file"] = ["A file field is required."] });
        var kind = form["kind"].FirstOrDefault() ?? "log";
        var result = await service.SaveAsync(sensorId, file, kind, cancellationToken);
        return result.Metadata is not null
            ? Results.Created($"/api/sensors/{sensorId}/attachments/{result.Metadata.Id}", result.Metadata)
            : Results.ValidationProblem(new Dictionary<string, string[]> { ["file"] = [result.Error ?? "Upload failed."] });
    }).DisableAntiforgery();

    attachments.MapGet("/{attachmentId:guid}", async (Guid sensorId, Guid attachmentId, SensorRegistry registry, AttachmentService service, CancellationToken cancellationToken) =>
    {
        if (registry.Get(sensorId) is null) return Results.NotFound();
        var metadata = service.Get(attachmentId);
        if (metadata is null || metadata.SensorId != sensorId) return Results.NotFound();
        var bytes = await service.ReadAsync(metadata, cancellationToken);
        return bytes is null ? Results.NotFound() : Results.File(bytes, metadata.ContentType, metadata.OriginalFileName);
    });
}

if (configuredStage >= 8)
{
    app.MapHub<TelemetryHub>("/hubs/telemetry");
    app.MapGet("/api/anomalies", (int? limit, AnomalyService anomalies) => Results.Ok(anomalies.GetRecent(limit ?? 50)))
        .RequireRateLimiting("api");
    app.MapPost("/api/anomalies/{id:guid}/acknowledge", (Guid id, AnomalyService anomalies) => anomalies.Acknowledge(id) ? Results.NoContent() : Results.NotFound())
        .RequireRateLimiting("api");
}

if (configuredStage >= 9)
{
    app.MapGet("/api/dashboard/summary", (SensorRegistry registry, TelemetryRepository telemetry, AnomalyService anomalies, IOptions<SmartXOptions> options) =>
    {
        var now = DateTimeOffset.UtcNow;
        var connected = registry.CountConnected(TimeSpan.FromSeconds(options.Value.DisconnectAfterSeconds), now);
        var total = registry.GetAll().Count;
        return Results.Ok(new DashboardSummary(
            total,
            connected,
            total - connected,
            anomalies.ActiveCount,
            telemetry.TotalReceived,
            telemetry.BufferedCount,
            telemetry.LastIngestionAt));
    }).RequireRateLimiting("api");
}

// Part 2: extensions of the SAME registered sensors and typed ingestion endpoints.
var stream = app.MapGroup("/api/stream").RequireRateLimiting("api");
stream.MapGet("/dashboard", (SmartXEngine engine, SensorRegistry registry) =>
{
    engine.EnsureRegistry(registry);
    return Results.Ok(engine.Snapshot());
});
stream.MapGet("/dashboard/filter", (SmartXEngine engine, SensorRegistry registry, string? search, string? category, bool? alertOnly) =>
{
    engine.EnsureRegistry(registry);
    return Results.Ok(engine.Snapshot(search, category, alertOnly ?? false));
});
stream.MapGet("/history/{deviceId}", (string deviceId, int? limit, DateTimeOffset? from, DateTimeOffset? to, SmartXEngine engine) =>
{
    if (!engine.TryGetDevice(deviceId, out _)) return Results.NotFound();
    if (from.HasValue && to.HasValue && from > to) return Results.BadRequest(new { error = "from must precede to" });
    return Results.Ok(engine.History(deviceId, limit ?? 120, from, to));
});
stream.MapPost("/searches", (SearchRequest query, SmartXEngine engine) =>
{
    engine.RecordSearch(query.Query);
    return Results.Accepted();
});
stream.MapPost("/commands", (CommandRequest command, SmartXEngine engine) =>
{
    var result = engine.SendCommand(command);
    return result.Ok ? Results.Ok(result.Command) : Results.BadRequest(new { error = result.Error });
});
stream.MapPost("/commands/undo", (SmartXEngine engine) =>
{
    var result = engine.UndoLast();
    return result.Ok ? Results.Ok(result.Command) : Results.BadRequest(new { error = result.Error });
});
stream.MapPost("/simulation/disconnect/{deviceId}", (string deviceId, SmartXEngine engine) =>
    engine.Disconnect(deviceId) ? Results.Ok(new { message = "Disconnect alert tracked once per node" }) : Results.NotFound());
// Explicitly labelled local simulation; genuine recovery comes from new hardware telemetry.
stream.MapPost("/simulation/heartbeat/{deviceId}", (string deviceId, SmartXEngine engine) =>
    engine.SimulateHeartbeat(deviceId) ? Results.Ok(new { message = "Simulated heartbeat restored" }) : Results.NotFound());
stream.MapPost("/simulation/critical/{deviceId}", async (string deviceId, SmartXEngine engine, SensorRegistry registry,
    TelemetryRepository repository, AnomalyService anomalies, IHubContext<TelemetryHub> hub) =>
{
    if (!engine.TryGetDevice(deviceId, out var device) || device is null) return Results.NotFound();
    if (device.Category == "Actuator") return Results.BadRequest(new { error = "Choose an environmental or power sensor" });
    if (!Guid.TryParse(device.Id, out var guid)) return Results.BadRequest();
    var sensor = registry.Get(guid);
    if (sensor is null) return Results.NotFound();
    var value = device.Category == "Power Consumption" ? 8500f :
        device.Metric.Contains("temperature", StringComparison.OrdinalIgnoreCase) ? 63f : 8f;
    var now = DateTimeOffset.UtcNow;
    var payload = new SmartX.Api.Models.TelemetryPacket<float> { DeviceId = guid, Metric = device.Metric,
        Value = value, Unit = device.Unit, Timestamp = now, CorrelationId = "p2-critical-demo" };
    engine.UpdateSignal(deviceId, payload.Metric, payload.Unit);
    var queued = engine.Ingest(new IngestTelemetryRequest(deviceId, JsonSerializer.SerializeToElement(value), now, "p2-critical-demo"));
    if (!queued.Ok) return Results.BadRequest(new { error = queued.Error });
    repository.Add(payload);
    registry.Touch(guid, now);
    anomalies.MarkConnected(guid);
    var anomaly = anomalies.Evaluate(sensor, payload);
    await hub.Clients.All.SendAsync("telemetryReceived", new TelemetryView(guid, payload.Metric, "float", value, null, payload.Unit, now, payload.CorrelationId));
    if (anomaly is not null) await hub.Clients.All.SendAsync("anomalyRaised", anomaly);
    return Results.Accepted(value: queued.Accepted);
});
stream.MapGet("/structure-evidence", (SmartXEngine engine) => Results.Ok(new {
    fifo = "Queue<TelemetryReading>", priority = "PriorityQueue<TelemetryReading,(int,long)>",
    undo = "Stack<CommandEvent>", devices = "Dictionary<string,Device>",
    history = "SortedDictionary<DateTimeOffset,List<TelemetryReading>>",
    faults = "HashSet<string>", suggestions = "thresholds + same-zone correlation + search/command co-occurrence",
    counters = engine.GetCounters(), duplicateAlertsSuppressed = engine.DuplicateAlertsSuppressed
}));

// Part 3: graph topology, traversal, routing and indexed time-range diagnostics.
// This module shares the SAME SensorRegistry, SmartXEngine and processed telemetry.
var mesh = app.MapGroup("/api/mesh").RequireRateLimiting("api");
mesh.MapGet("/overview", (MeshTopologyService service) => Results.Ok(service.Snapshot()));
mesh.MapGet("/traverse", (string? method, string? from, MeshTopologyService service) =>
{
    var algorithm = (method ?? "bfs").ToLowerInvariant();
    if (algorithm is not ("bfs" or "dfs")) return Results.BadRequest(new { error = "method must be bfs or dfs" });
    var origin = from ?? MeshAlgorithms.Gateway;
    if (origin != MeshAlgorithms.Gateway && !service.Contains(origin))
        return Results.NotFound(new { error = "Unknown start node" });
    return Results.Ok(service.Traverse(algorithm, origin));
});
mesh.MapGet("/route/{deviceId}", (string deviceId, string? algorithm, MeshTopologyService service) =>
{
    if (!service.Contains(deviceId)) return Results.NotFound(new { error = "Sensor MAC/ID was not found" });
    var selected = (algorithm ?? "shortest").ToLowerInvariant();
    if (selected is not ("shortest" or "mst")) return Results.BadRequest(new { error = "algorithm must be shortest or mst" });
    return Results.Ok(service.Route(deviceId, selected));
});
mesh.MapGet("/history/{deviceId}", (string deviceId, DateTimeOffset? from, DateTimeOffset? to,
    int? limit, MeshTopologyService topology, SmartXEngine engine, MeshHistoryService history) =>
{
    if (!engine.TryGetDevice(deviceId, out var device) || device is null || !topology.Contains(device.Id))
        return Results.NotFound(new { error = "Unknown sensor MAC/ID" });
    if (from.HasValue && to.HasValue && from > to)
        return Results.BadRequest(new { error = "from must be before or equal to to" });
    return Results.Ok(history.Query(device.Id, engine, from, to, Math.Clamp(limit ?? 100, 1, 500)));
});
mesh.MapPost("/links", (MeshLinkRequest link, MeshTopologyService service) =>
{
    var result = service.Upsert(link);
    return result.Ok ? Results.Ok(result.Edge) : Results.BadRequest(new { error = result.Error });
});
mesh.MapDelete("/links", (string from, string to, MeshTopologyService service) =>
    service.RemoveLink(from, to) ? Results.NoContent() : Results.NotFound());
mesh.MapPost("/simulation/offline/{deviceId}", (string deviceId, MeshTopologyService service) =>
{
    var changed = service.SetOffline(deviceId, true);
    return changed.Ok ? Results.Ok(new { message = changed.Error, simulation = true }) :
        Results.BadRequest(new { error = changed.Error });
});
mesh.MapPost("/simulation/restore/{deviceId}", (string deviceId, MeshTopologyService service) =>
{
    var changed = service.SetOffline(deviceId, false);
    return changed.Ok ? Results.Ok(new { message = changed.Error, simulation = true }) :
        Results.BadRequest(new { error = changed.Error });
});
mesh.MapPost("/simulation/reset", (MeshTopologyService service) => Results.Ok(service.Reset()));
mesh.MapGet("/algorithm-evidence", (MeshTopologyService service) =>
{
    var topology = service.Snapshot();
    var kruskal = MeshAlgorithms.Kruskal(topology.Nodes.Where(x =>
        topology.BfsOrder.Contains(x.Id)).ToArray(), topology.Links);
    return Results.Ok(new
    {
        tree = "custom bounded timestamp AVL tree; O(log n + k) range query",
        graph = "undirected weighted adjacency lists",
        bfs = topology.BfsOrder, dfs = topology.DfsOrder,
        primCost = topology.MstTotalCost,
        kruskalCost = Math.Round(kruskal.Sum(x => x.Cost), 2),
        primMatchesKruskal = Math.Abs(topology.MstTotalCost - kruskal.Sum(x => x.Cost)) < 0.001,
        shortestPath = "Dijkstra weighted shortest path to gateway",
        note = "MST is minimum total link cost; Dijkstra minimises one route. Costs are illustrative, not measured energy."
    });
});

app.Run();

static (SensorProfile? Sensor, IResult? Error) ValidateTelemetry(Guid deviceId, string metric, string unit, DateTimeOffset timestamp, SensorRegistry registry)
{
    var sensor = registry.Get(deviceId);
    if (sensor is null) return (null, Results.ValidationProblem(new Dictionary<string, string[]> { ["deviceId"] = ["The sensor is not registered."] }));
    if (string.IsNullOrWhiteSpace(metric) || metric.Trim().Length > 80)
        return (sensor, Results.ValidationProblem(new Dictionary<string, string[]> { ["metric"] = ["Metric is required and must be 80 characters or fewer."] }));
    if (string.IsNullOrWhiteSpace(unit) || unit.Trim().Length > 24)
        return (sensor, Results.ValidationProblem(new Dictionary<string, string[]> { ["unit"] = ["Unit is required and must be 24 characters or fewer."] }));
    var now = DateTimeOffset.UtcNow;
    if (timestamp > now.AddMinutes(5) || timestamp < now.AddDays(-7))
        return (sensor, Results.ValidationProblem(new Dictionary<string, string[]> { ["timestamp"] = ["Timestamp must be within the last 7 days and no more than 5 minutes in the future."] }));
    return (sensor, null);
}

static TelemetryView ToFloatView(TelemetryPacket<float> x) => new(x.DeviceId, x.Metric, "float", x.Value, null, x.Unit, x.Timestamp, x.CorrelationId);
static TelemetryView ToIntView(TelemetryPacket<int> x) => new(x.DeviceId, x.Metric, "int", x.Value, null, x.Unit, x.Timestamp, x.CorrelationId);
static TelemetryView ToBoolView(TelemetryPacket<bool> x) => new(x.DeviceId, x.Metric, "bool", null, x.Value, x.Unit, x.Timestamp, x.CorrelationId);

public partial class Program;
