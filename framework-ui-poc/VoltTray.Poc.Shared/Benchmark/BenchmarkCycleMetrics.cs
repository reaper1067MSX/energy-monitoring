using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using VoltTray.Poc.Shared.Serialization;

namespace VoltTray.Poc.Shared.Benchmark;

public static class BenchmarkCycleMetrics
{
    public static long StartTimestamp() => Stopwatch.GetTimestamp();

    public static double ElapsedMilliseconds(long startTimestamp) =>
        Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

    public static double ComputeMean(IReadOnlyList<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return 0.0;
        }

        double sum = 0.0;
        for (int i = 0; i < values.Count; i++)
        {
            sum += values[i];
        }

        return sum / values.Count;
    }

    public static double ComputeMax(IReadOnlyList<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return 0.0;
        }

        double max = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            if (values[i] > max)
            {
                max = values[i];
            }
        }

        return max;
    }

    public static double ComputePercentile(IReadOnlyList<double> values, double percentile = BenchmarkConstants.P95Percentile)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0)
        {
            return 0.0;
        }

        double[] sorted = [.. values];
        Array.Sort(sorted);
        double clamped = Math.Clamp(percentile, 0.0, 1.0);
        int index = (int)Math.Ceiling(clamped * sorted.Length) - 1;
        return sorted[Math.Clamp(index, 0, sorted.Length - 1)];
    }

    public static (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) CaptureMemorySnapshot()
    {
        using Process process = Process.GetCurrentProcess();
        process.Refresh();
        long managedHeap = GC.GetTotalMemory(forceFullCollection: false);
        return (process.WorkingSet64, process.PrivateMemorySize64, managedHeap);
    }

    public static async Task<(long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes)> ForceGcAndSettleAsync(
        int settleSeconds,
        CancellationToken cancellationToken = default)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        if (settleSeconds > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(settleSeconds), cancellationToken).ConfigureAwait(false);
        }

        return CaptureMemorySnapshot();
    }

    public static BenchmarkResultRecord BuildResult(
        string framework,
        PocRenderMode renderMode,
        PocRunMode runMode,
        int settleSeconds,
        IReadOnlyList<CycleTimingRecord> cycles,
        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory,
        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory,
        string? notes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(framework);
        ArgumentNullException.ThrowIfNull(cycles);

        double[] openLatencies = new double[cycles.Count];
        double[] tabLatencies = new double[cycles.Count];
        for (int i = 0; i < cycles.Count; i++)
        {
            openLatencies[i] = cycles[i].OpenMs;
            tabLatencies[i] = cycles[i].TabSwitchMs;
        }

        return new BenchmarkResultRecord(
            Framework: framework,
            RenderMode: renderMode.ToString(),
            DotNetVersion: RuntimeInformation.FrameworkDescription,
            IsAotCompiled: !RuntimeFeature.IsDynamicCodeSupported,
            Mode: runMode.ToString(),
            CycleCount: cycles.Count,
            SettleSeconds: settleSeconds,
            Cycles: cycles,
            MeanOpenLatencyMs: Math.Round(ComputeMean(openLatencies), 3),
            P95OpenLatencyMs: Math.Round(ComputePercentile(openLatencies), 3),
            MaxOpenLatencyMs: Math.Round(ComputeMax(openLatencies), 3),
            MeanTabSwitchLatencyMs: Math.Round(ComputeMean(tabLatencies), 3),
            P95TabSwitchLatencyMs: Math.Round(ComputePercentile(tabLatencies), 3),
            MaxTabSwitchLatencyMs: Math.Round(ComputeMax(tabLatencies), 3),
            PreBenchmarkWorkingSetBytes: preMemory.WorkingSetBytes,
            PreBenchmarkPrivateMemoryBytes: preMemory.PrivateMemoryBytes,
            PreBenchmarkManagedHeapBytes: preMemory.ManagedHeapBytes,
            PostGcWorkingSetBytes: postMemory.WorkingSetBytes,
            PostGcPrivateMemoryBytes: postMemory.PrivateMemoryBytes,
            PostGcManagedHeapBytes: postMemory.ManagedHeapBytes,
            MemoryDeltaBytes: postMemory.PrivateMemoryBytes - preMemory.PrivateMemoryBytes,
            GcGen0Count: GC.CollectionCount(0),
            GcGen1Count: GC.CollectionCount(1),
            GcGen2Count: GC.CollectionCount(2),
            CompletedUtc: DateTimeOffset.UtcNow,
            Notes: notes);
    }

    public static string SerializeIndented(BenchmarkResultRecord result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return JsonSerializer.Serialize(result, PocJsonSerializerContext.Default.BenchmarkResultRecord);
    }

    public static string SerializeCompact(BenchmarkResultRecord result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return JsonSerializer.Serialize(result, PocCompactJsonSerializerContext.Default.BenchmarkResultRecord);
    }

    public static async Task WriteResultAsync(
        BenchmarkResultRecord result,
        string? outputPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string indentedJson = SerializeIndented(result);
            await File.WriteAllTextAsync(outputPath, indentedJson, Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        }

        string compactJson = SerializeCompact(result);
        Console.WriteLine(string.Concat(BenchmarkConstants.JsonStdoutPrefix, compactJson));
    }
}
