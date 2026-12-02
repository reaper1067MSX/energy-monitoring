namespace VoltTray.Poc.Shared.Benchmark;

public static class BenchmarkConstants
{
    public const int DefaultCycleCount = 20;
    public const int DefaultSettleSeconds = 30;
    public const int DefaultDurationSeconds = 0;
    public const int DefaultIntervalMs = 2000;
    public const double P95Percentile = 0.95;

    public const string FlagPrefix = "--";
    public const string StandbyFlag = "--standby";
    public const string BenchmarkCyclesFlag = "--benchmark-cycles";
    public const string SettleSecondsFlag = "--settle-seconds";
    public const string DurationSecondsFlag = "--duration-seconds";
    public const string IntervalMsFlag = "--interval-ms";
    public const string SoftwareFlag = "--software";
    public const string GpuFlag = "--gpu";
    public const string OutputFlag = "--output";
    public const string DemoDateFlag = "--demo-date";
    public const string DemoDateFormat = "yyyy-MM-dd";
    public const string JsonStdoutPrefix = "VOLTTRAY_BENCHMARK_JSON:";
}
