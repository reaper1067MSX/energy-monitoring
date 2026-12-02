using System.Text.Json.Serialization;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Serialization;

[JsonSourceGenerationOptions(
    WriteIndented = false,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(BenchmarkResultRecord))]
[JsonSerializable(typeof(CycleTimingRecord))]
[JsonSerializable(typeof(UpsTelemetrySnapshot))]
[JsonSerializable(typeof(DailyTelemetrySummary))]
[JsonSerializable(typeof(PowerOutageEvent))]
[JsonSerializable(typeof(TelemetryHistorySnapshot))]
[JsonSerializable(typeof(PopoverLayoutState))]
public partial class PocCompactJsonSerializerContext : JsonSerializerContext;
