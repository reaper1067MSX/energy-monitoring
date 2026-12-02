using System.Globalization;

namespace VoltTray.Poc.Shared.Benchmark;

public sealed record BenchmarkRunnerOptions(
    PocRunMode Mode,
    int CycleCount,
    int SettleSeconds,
    int DurationSeconds,
    int IntervalMs,
    PocRenderMode RenderMode,
    string? OutputPath,
    DateOnly? DemoDate = null)
{
    public static BenchmarkRunnerOptions Default { get; } = new(
        Mode: PocRunMode.Interactive,
        CycleCount: BenchmarkConstants.DefaultCycleCount,
        SettleSeconds: BenchmarkConstants.DefaultSettleSeconds,
        DurationSeconds: BenchmarkConstants.DefaultDurationSeconds,
        IntervalMs: BenchmarkConstants.DefaultIntervalMs,
        RenderMode: PocRenderMode.Default,
        OutputPath: null,
        DemoDate: null);

    public static bool TryParse(string[] args, out BenchmarkRunnerOptions options, out string? error)
    {
        ArgumentNullException.ThrowIfNull(args);

        PocRunMode? parsedMode = null;
        int cycleCount = BenchmarkConstants.DefaultCycleCount;
        int settleSeconds = BenchmarkConstants.DefaultSettleSeconds;
        int durationSeconds = BenchmarkConstants.DefaultDurationSeconds;
        int intervalMs = BenchmarkConstants.DefaultIntervalMs;
        PocRenderMode? parsedRenderMode = null;
        string? outputPath = null;
        DateOnly? demoDate = null;

        bool hasSettleSeconds = false;
        bool hasDurationSeconds = false;
        bool hasIntervalMs = false;
        bool hasOutputPath = false;
        bool hasDemoDate = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.IsNullOrWhiteSpace(arg))
            {
                continue;
            }

            if (arg.Equals(BenchmarkConstants.StandbyFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (parsedMode is not null)
                {
                    options = Default;
                    error = parsedMode == PocRunMode.Standby
                        ? $"Duplicate run-mode flag '{BenchmarkConstants.StandbyFlag}'."
                        : $"Conflicting run-mode flags: '{BenchmarkConstants.StandbyFlag}' cannot be combined with '{BenchmarkConstants.BenchmarkCyclesFlag}'.";
                    return false;
                }

                parsedMode = PocRunMode.Standby;
            }
            else if (arg.Equals(BenchmarkConstants.BenchmarkCyclesFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (parsedMode is not null)
                {
                    options = Default;
                    error = parsedMode == PocRunMode.BenchmarkCycles
                        ? $"Duplicate run-mode flag '{BenchmarkConstants.BenchmarkCyclesFlag}'."
                        : $"Conflicting run-mode flags: '{BenchmarkConstants.BenchmarkCyclesFlag}' cannot be combined with '{BenchmarkConstants.StandbyFlag}'.";
                    return false;
                }

                if (!TryReadRequiredValue(args, ref i, BenchmarkConstants.BenchmarkCyclesFlag, out string rawCycleCount, out string? readError))
                {
                    options = Default;
                    error = $"{readError} Expected a positive integer <N>.";
                    return false;
                }

                if (!int.TryParse(rawCycleCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out cycleCount) || cycleCount <= 0)
                {
                    options = Default;
                    error = $"Invalid value for {BenchmarkConstants.BenchmarkCyclesFlag}: expected a positive integer <N>.";
                    return false;
                }

                parsedMode = PocRunMode.BenchmarkCycles;
            }
            else if (arg.Equals(BenchmarkConstants.SettleSecondsFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (hasSettleSeconds)
                {
                    options = Default;
                    error = $"Duplicate option '{BenchmarkConstants.SettleSecondsFlag}'.";
                    return false;
                }

                if (!TryReadRequiredValue(args, ref i, BenchmarkConstants.SettleSecondsFlag, out string rawSettle, out string? readError))
                {
                    options = Default;
                    error = $"{readError} Expected a non-negative integer <N>.";
                    return false;
                }

                if (!int.TryParse(rawSettle, NumberStyles.Integer, CultureInfo.InvariantCulture, out settleSeconds) || settleSeconds < 0)
                {
                    options = Default;
                    error = $"Invalid value for {BenchmarkConstants.SettleSecondsFlag}: expected a non-negative integer <N>.";
                    return false;
                }

                hasSettleSeconds = true;
            }
            else if (arg.Equals(BenchmarkConstants.DurationSecondsFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (hasDurationSeconds)
                {
                    options = Default;
                    error = $"Duplicate option '{BenchmarkConstants.DurationSecondsFlag}'.";
                    return false;
                }

                if (!TryReadRequiredValue(args, ref i, BenchmarkConstants.DurationSecondsFlag, out string rawDuration, out string? readError))
                {
                    options = Default;
                    error = $"{readError} Expected a non-negative integer <N>.";
                    return false;
                }

                if (!int.TryParse(rawDuration, NumberStyles.Integer, CultureInfo.InvariantCulture, out durationSeconds) || durationSeconds < 0)
                {
                    options = Default;
                    error = $"Invalid value for {BenchmarkConstants.DurationSecondsFlag}: expected a non-negative integer <N>.";
                    return false;
                }

                hasDurationSeconds = true;
            }
            else if (arg.Equals(BenchmarkConstants.IntervalMsFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (hasIntervalMs)
                {
                    options = Default;
                    error = $"Duplicate option '{BenchmarkConstants.IntervalMsFlag}'.";
                    return false;
                }

                if (!TryReadRequiredValue(args, ref i, BenchmarkConstants.IntervalMsFlag, out string rawInterval, out string? readError))
                {
                    options = Default;
                    error = $"{readError} Expected a positive integer <N>.";
                    return false;
                }

                if (!int.TryParse(rawInterval, NumberStyles.Integer, CultureInfo.InvariantCulture, out intervalMs) || intervalMs <= 0)
                {
                    options = Default;
                    error = $"Invalid value for {BenchmarkConstants.IntervalMsFlag}: expected a positive integer <N>.";
                    return false;
                }

                hasIntervalMs = true;
            }
            else if (arg.Equals(BenchmarkConstants.SoftwareFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (parsedRenderMode is not null)
                {
                    options = Default;
                    error = parsedRenderMode == PocRenderMode.Software
                        ? $"Duplicate render-mode flag '{BenchmarkConstants.SoftwareFlag}'."
                        : $"Conflicting render-mode flags: '{BenchmarkConstants.SoftwareFlag}' cannot be combined with '{BenchmarkConstants.GpuFlag}'.";
                    return false;
                }

                parsedRenderMode = PocRenderMode.Software;
            }
            else if (arg.Equals(BenchmarkConstants.GpuFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (parsedRenderMode is not null)
                {
                    options = Default;
                    error = parsedRenderMode == PocRenderMode.Gpu
                        ? $"Duplicate render-mode flag '{BenchmarkConstants.GpuFlag}'."
                        : $"Conflicting render-mode flags: '{BenchmarkConstants.GpuFlag}' cannot be combined with '{BenchmarkConstants.SoftwareFlag}'.";
                    return false;
                }

                parsedRenderMode = PocRenderMode.Gpu;
            }
            else if (arg.Equals(BenchmarkConstants.OutputFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (hasOutputPath)
                {
                    options = Default;
                    error = $"Duplicate option '{BenchmarkConstants.OutputFlag}'.";
                    return false;
                }

                if (!TryReadRequiredValue(args, ref i, BenchmarkConstants.OutputFlag, out string rawOutputPath, out string? readError))
                {
                    options = Default;
                    error = readError;
                    return false;
                }

                outputPath = rawOutputPath;
                hasOutputPath = true;
            }
            else if (arg.Equals(BenchmarkConstants.DemoDateFlag, StringComparison.OrdinalIgnoreCase))
            {
                if (hasDemoDate)
                {
                    options = Default;
                    error = $"Duplicate option '{BenchmarkConstants.DemoDateFlag}'.";
                    return false;
                }

                if (!TryReadRequiredValue(args, ref i, BenchmarkConstants.DemoDateFlag, out string rawDemoDate, out string? readError))
                {
                    options = Default;
                    error = $"{readError} Expected date in {BenchmarkConstants.DemoDateFormat} format.";
                    return false;
                }

                if (!DateOnly.TryParseExact(
                        rawDemoDate,
                        BenchmarkConstants.DemoDateFormat,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out DateOnly parsedDemoDate))
                {
                    options = Default;
                    error = $"Invalid value for {BenchmarkConstants.DemoDateFlag}: expected date in {BenchmarkConstants.DemoDateFormat} format.";
                    return false;
                }

                demoDate = parsedDemoDate;
                hasDemoDate = true;
            }
            else
            {
                options = Default;
                error = $"Unknown option: '{arg}'.";
                return false;
            }
        }

        options = new BenchmarkRunnerOptions(
            Mode: parsedMode ?? PocRunMode.Interactive,
            CycleCount: cycleCount,
            SettleSeconds: settleSeconds,
            DurationSeconds: durationSeconds,
            IntervalMs: intervalMs,
            RenderMode: parsedRenderMode ?? PocRenderMode.Default,
            OutputPath: outputPath,
            DemoDate: demoDate);
        error = null;
        return true;
    }

    private static bool TryReadRequiredValue(
        string[] args,
        ref int index,
        string flag,
        out string value,
        out string? error)
    {
        if (index + 1 >= args.Length)
        {
            value = string.Empty;
            error = $"Missing value for {flag}.";
            return false;
        }

        string next = args[index + 1];
        if (string.IsNullOrWhiteSpace(next) || next.StartsWith(BenchmarkConstants.FlagPrefix, StringComparison.Ordinal))
        {
            value = string.Empty;
            error = $"Missing value for {flag}: unexpected token '{next}'.";
            return false;
        }

        index++;
        value = next;
        error = null;
        return true;
    }
}
