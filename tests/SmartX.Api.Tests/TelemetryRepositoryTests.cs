using Microsoft.Extensions.Options;
using SmartX.Api.Models;
using SmartX.Api.Options;
using SmartX.Api.Services;

namespace SmartX.Api.Tests;

public sealed class TelemetryRepositoryTests
{
    [Fact]
    public void Device_Query_Filters_By_Metric_And_Tracks_Total_Accepted()
    {
        var repository = new TelemetryRepository(
            Microsoft.Extensions.Options.Options.Create(
                new SmartXOptions { MaxRecentTelemetry = 100 }));

        var deviceId = Guid.NewGuid();

        repository.Add(new TelemetryPacket<float>
        {
            DeviceId = deviceId,
            Metric = "temperature",
            Value = 22.1f,
            Unit = "°C"
        });

        repository.Add(new TelemetryPacket<float>
        {
            DeviceId = deviceId,
            Metric = "soil_moisture",
            Value = 48.2f,
            Unit = "%"
        });

        repository.Add(new TelemetryPacket<int>
        {
            DeviceId = deviceId,
            Metric = "power_wattage",
            Value = 1200,
            Unit = "W"
        });

        var result = repository.GetForDevice(deviceId, "temperature", 20);

        Assert.Single(result);
        Assert.Equal("temperature", result[0].Metric);
        Assert.Equal(3L, repository.TotalReceived);
        Assert.Equal(3L, repository.BufferedCount);
    }
}
