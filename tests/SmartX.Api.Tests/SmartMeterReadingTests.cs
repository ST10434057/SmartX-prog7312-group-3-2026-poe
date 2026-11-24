using SmartX.Api.Models;

namespace SmartX.Api.Tests;

public sealed class SmartMeterReadingTests
{
    [Fact]
    public void Plus_Aggregates_Wattage()
    {
        var a = new SmartMeterReading("A", 1200);
        var b = new SmartMeterReading("B", 800);
        var result = a + b;
        Assert.Equal(2000, result.Watts);
    }

    [Fact]
    public void Comparison_Uses_Wattage()
    {
        Assert.True(new SmartMeterReading("A", 1201) > new SmartMeterReading("B", 1200));
    }
}
