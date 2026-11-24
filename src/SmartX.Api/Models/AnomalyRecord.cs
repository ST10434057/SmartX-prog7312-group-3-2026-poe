namespace SmartX.Api.Models;

public enum AnomalySeverity
{
    Info = 1,
    Warning = 2,
    Critical = 3
}

public sealed record AnomalyRecord(
    Guid Id,
    Guid DeviceId,
    string DeviceName,
    string Metric,
    AnomalySeverity Severity,
    string Summary,
    string Detail,
    string RecommendedAction,
    double? NumericValue,
    DateTimeOffset Timestamp,
    bool Acknowledged = false);
