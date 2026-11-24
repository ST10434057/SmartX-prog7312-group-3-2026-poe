using SmartX.Api.Models;

namespace SmartX.Api.Services;

public sealed class TelemetryBatchBuffer
{
    /// <summary>
    /// Demonstrates the assignment's jagged-array requirement: raw sequential
    /// gateway batches are kept in float[][] form first, then transferred into
    /// a capacity-sized generic List&lt;float&gt; for efficient downstream handling.
    /// </summary>
    public BatchAnalysisResult AnalyzeAndTransfer(float[][] rawBatches)
    {
        ArgumentNullException.ThrowIfNull(rawBatches);
        if (rawBatches.Length == 0) throw new ArgumentException("At least one telemetry batch is required.", nameof(rawBatches));
        if (rawBatches.Length > 1000) throw new ArgumentException("Too many batches in one request.", nameof(rawBatches));

        var total = 0;
        foreach (var row in rawBatches)
        {
            if (row is null) throw new ArgumentException("Jagged arrays cannot contain null rows.", nameof(rawBatches));
            total = checked(total + row.Length);
        }
        if (total == 0 || total > 250_000) throw new ArgumentException("Batch payload must contain between 1 and 250,000 readings.", nameof(rawBatches));

        var optimized = new List<float>(total);
        foreach (var row in rawBatches) optimized.AddRange(row);

        return new BatchAnalysisResult(
            rawBatches.Length,
            optimized.Count,
            optimized.Min(),
            optimized.Max(),
            optimized.Average(x => (double)x),
            optimized.Take(12).ToArray());
    }

    public float[][] BuildMockBatches(int batchCount, int readingsPerBatch, Random random)
    {
        batchCount = Math.Clamp(batchCount, 1, 500);
        readingsPerBatch = Math.Clamp(readingsPerBatch, 1, 1000);
        var batches = new float[batchCount][];
        for (var batch = 0; batch < batchCount; batch++)
        {
            batches[batch] = new float[readingsPerBatch];
            for (var i = 0; i < readingsPerBatch; i++)
                batches[batch][i] = 35f + (float)(random.NextDouble() * 30d);
        }
        return batches;
    }
}
