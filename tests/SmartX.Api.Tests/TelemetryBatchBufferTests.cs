using SmartX.Api.Services;

namespace SmartX.Api.Tests;

public sealed class TelemetryBatchBufferTests
{
    [Fact]
    public void Jagged_Array_Transfers_To_Optimized_List()
    {
        var result = new TelemetryBatchBuffer().AnalyzeAndTransfer([[1f, 2f], [3f], [4f, 5f, 6f]]);
        Assert.Equal(3, result.BatchCount);
        Assert.Equal(6, result.ReadingCount);
        Assert.Equal(3.5, result.Average, 3);
    }
}
