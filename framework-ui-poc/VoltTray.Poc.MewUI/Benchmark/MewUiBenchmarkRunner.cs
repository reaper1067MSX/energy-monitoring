using Aprillz.MewUI;
using Aprillz.MewUI.Controls;
using VoltTray.Poc.MewUI.Tray;
using VoltTray.Poc.MewUI.Views;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.MewUI.Benchmark;

internal static class MewUiBenchmarkRunner
{
    private const int TooltipDaySamples = 5;

    public static string GetFrameworkName(string chartEngine) =>
        $"MewUI 0.22.1 ({chartEngine})";

    public static async Task RunStandbyAsync(
        BenchmarkRunnerOptions options,
        SimulatedTelemetryProvider provider,
        Win32TrayHost trayHost,
        string chartEngine,
        Action<int> shutdownWithCode)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(trayHost);
        ArgumentNullException.ThrowIfNull(shutdownWithCode);

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();

        trayHost.Show(PopoverPresentationBuilder.FormatTrayTooltip(provider.CurrentTelemetry));

        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(options.IntervalMs)
        };
        timer.Tick += () =>
        {
            provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
            trayHost.Update(PopoverPresentationBuilder.FormatTrayTooltip(provider.CurrentTelemetry));
        };
        timer.Start();

        if (options.DurationSeconds > 0)
        {
            await Task.Delay(TimeSpan.FromSeconds(options.DurationSeconds)).ConfigureAwait(true);
        }

        timer.Stop();

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();

        BenchmarkResultRecord result = BenchmarkCycleMetrics.BuildResult(
            framework: GetFrameworkName(chartEngine),
            renderMode: options.RenderMode,
            runMode: options.Mode,
            settleSeconds: 0,
            cycles: [],
            preMemory: preMemory,
            postMemory: postMemory,
            notes: $"MewUI {chartEngine} standby run completed ({options.DurationSeconds}s, interval {options.IntervalMs}ms).");

        await BenchmarkCycleMetrics.WriteResultAsync(result, options.OutputPath).ConfigureAwait(true);
        shutdownWithCode(0);
    }

    public static async Task RunBenchmarkCyclesAsync(
        BenchmarkRunnerOptions options,
        SimulatedTelemetryProvider provider,
        Win32TrayHost trayHost,
        PopoverView popover,
        string chartEngine,
        Action<int> shutdownWithCode)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(trayHost);
        ArgumentNullException.ThrowIfNull(popover);
        ArgumentNullException.ThrowIfNull(shutdownWithCode);

        try
        {
            trayHost.Show(PopoverPresentationBuilder.FormatTrayTooltip(provider.CurrentTelemetry));
            await WaitForUiIdleAsync().ConfigureAwait(true);

            (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
                BenchmarkCycleMetrics.CaptureMemorySnapshot();

            var cycles = new List<CycleTimingRecord>(options.CycleCount);
            for (int i = 0; i < options.CycleCount; i++)
            {
                popover.SetActiveTab(HistoryViewTab.FiveDays);

                long tOpen = BenchmarkCycleMetrics.StartTimestamp();
                popover.Show();
                await WaitForUiIdleAsync().ConfigureAwait(true);
                double openMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tOpen);

                long tTab = BenchmarkCycleMetrics.StartTimestamp();
                popover.SetActiveTab(HistoryViewTab.Month);
                await WaitForUiIdleAsync().ConfigureAwait(true);
                double tabSwitchMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTab);

                IReadOnlyList<Border> dayTargets = popover.GetMonthDayTooltipTargets(TooltipDaySamples);
                if (dayTargets.Count < TooltipDaySamples)
                {
                    throw new InvalidOperationException($"Expected at least {TooltipDaySamples} Month day cells, found {dayTargets.Count}.");
                }

                long tHover = BenchmarkCycleMetrics.StartTimestamp();
                for (int d = 0; d < dayTargets.Count; d++)
                {
                    _ = dayTargets[d].ToolTip;
                    await WaitForUiIdleAsync().ConfigureAwait(true);
                }
                double tooltipHoverMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tHover);

                long tOutages = BenchmarkCycleMetrics.StartTimestamp();
                popover.SetActiveTab(HistoryViewTab.OutageDays);
                await WaitForUiIdleAsync().ConfigureAwait(true);
                tabSwitchMs += BenchmarkCycleMetrics.ElapsedMilliseconds(tOutages);

                long tTheme = BenchmarkCycleMetrics.StartTimestamp();
                popover.ToggleTheme();
                await WaitForUiIdleAsync().ConfigureAwait(true);
                double themeToggleMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTheme);

                long tClose = BenchmarkCycleMetrics.StartTimestamp();
                popover.Hide();
                await WaitForUiIdleAsync().ConfigureAwait(true);
                double closeMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tClose);

                cycles.Add(new CycleTimingRecord(
                    CycleIndex: i + 1,
                    OpenMs: Math.Round(openMs, 3),
                    TabSwitchMs: Math.Round(tabSwitchMs, 3),
                    TooltipHoverMs: Math.Round(tooltipHoverMs, 3),
                    ThemeToggleMs: Math.Round(themeToggleMs, 3),
                    CloseMs: Math.Round(closeMs, 3)));

                provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
                trayHost.Update(PopoverPresentationBuilder.FormatTrayTooltip(provider.CurrentTelemetry));
                popover.Refresh();
            }

            popover.Close();

            (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory =
                await Task.Run(() => BenchmarkCycleMetrics.ForceGcAndSettleAsync(options.SettleSeconds)).ConfigureAwait(true);

            BenchmarkResultRecord result = BenchmarkCycleMetrics.BuildResult(
                framework: GetFrameworkName(chartEngine),
                renderMode: options.RenderMode,
                runMode: options.Mode,
                settleSeconds: options.SettleSeconds,
                cycles: cycles,
                preMemory: preMemory,
                postMemory: postMemory,
                notes: $"MewUI 0.22.1 Layout A ({chartEngine}, {options.RenderMode} backend).");

            await BenchmarkCycleMetrics.WriteResultAsync(result, options.OutputPath).ConfigureAwait(true);
            shutdownWithCode(0);
        }
        catch (Exception ex)
        {
            popover.Close();
            Console.Error.WriteLine(ex.ToString());
            shutdownWithCode(1);
        }
    }

    private static Task WaitForUiIdleAsync()
    {
        return Task.Delay(1);
    }
}
