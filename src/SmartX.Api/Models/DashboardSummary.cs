namespace SmartX.Api.Models;

public sealed record DashboardSummary(
    int RegisteredSensors,
    int ConnectedSensors,
    int DisconnectedSensors,
    int ActiveAnomalies,
    long TotalTelemetryPackets,
    long BufferedTelemetryPackets,
    DateTimeOffset? LastIngestionAt);

public sealed record BatchAnalysisResult(
    int BatchCount,
    int ReadingCount,
    float Minimum,
    float Maximum,
    double Average,
    IReadOnlyList<float> OptimizedListPreview);
