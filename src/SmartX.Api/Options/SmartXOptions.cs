namespace SmartX.Api.Options;

public sealed class SmartXOptions
{
    public int Stage { get; set; } = 10;
    public int DisconnectAfterSeconds { get; set; } = 20;
    public int MaxRecentTelemetry { get; set; } = 5000;
    public long MaxUploadBytes { get; set; } = 8 * 1024 * 1024;
}
