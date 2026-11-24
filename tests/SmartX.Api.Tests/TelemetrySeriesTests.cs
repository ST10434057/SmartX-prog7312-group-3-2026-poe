using SmartX.Api.Models;
using SmartX.Api.Services;

namespace SmartX.Api.Tests;

public sealed class TelemetrySeriesTests
{
    [Fact]
    public void Generic_Series_Remains_Strongly_Typed()
    {
        var series = new TelemetrySeries<float>(100);
        series.Add(new TelemetryPacket<float> { DeviceId = Guid.NewGuid(), Metric = "temperature", Value = 23.4f, Unit = "°C" });
        var latest = series.Latest(1);
        Assert.Single(latest);
        Assert.IsType<float>(latest[0].Value);
    }

    [Fact]
    public void Circular_Buffer_Keeps_Latest_Items_In_Chronological_Order()
    {
        var series = new TelemetrySeries<int>(100);
        var deviceId = Guid.NewGuid();

        for (var value = 0; value < 105; value++)
        {
            series.Add(new TelemetryPacket<int>
            {
                DeviceId = deviceId,
                Metric = "power_wattage",
                Value = value,
                Unit = "W",
                Timestamp = DateTimeOffset.UtcNow.AddSeconds(value)
            });
        }

        Assert.Equal(100L, series.Count);
        Assert.Equal(105L, series.TotalAdded);
        Assert.Equal(new[] { 102, 103, 104 }, series.Latest(3).Select(x => x.Value).ToArray());
    }
}
