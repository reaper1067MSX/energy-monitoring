using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.WebView2.Bridge;
using VoltTray.Poc.WebView2.Popover;

namespace VoltTray.Poc.WebView2.Benchmark;

internal static class WebView2BenchmarkRunner
{
    private const string FrameworkName = "WebView2 (On-Demand)";
    private const int TooltipDaySamples = 5;

    public static async Task RunBenchmarkCyclesAsync(
        BenchmarkRunnerOptions options,
        SimulatedTelemetryProvider provider,
        WebView2PopoverHost host,
        PocThemeMode initialTheme,
        Action<UpsTelemetrySnapshot> updateTray,
        Action<int> exitApplication)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(updateTray);
        ArgumentNullException.ThrowIfNull(exitApplication);

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();
        var cycles = new List<CycleTimingRecord>(options.CycleCount);

        try
        {
            updateTray(provider.CurrentTelemetry);
            preMemory = BenchmarkCycleMetrics.CaptureMemorySnapshot();

            PocThemeMode theme = initialTheme;

            for (int i = 0; i < options.CycleCount; i++)
            {
                HistoryViewTab activeTab = HistoryViewTab.FiveDays;
                PopoverLayoutState initialLayout = PopoverPresentationBuilder.Build(
                    provider.CurrentTelemetry,
                    provider.CurrentHistory,
                    activeTab,
                    theme,
                    options.DemoDate);

                long tOpen = BenchmarkCycleMetrics.StartTimestamp();
                await host.OpenAsync(
                    initialLayout,
                    static _ => Task.CompletedTask,
                    onAutoHide: null,
                    suppressAutoHide: true).ConfigureAwait(true);
                double openMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tOpen);

                long tTabMonth = BenchmarkCycleMetrics.StartTimestamp();
                activeTab = HistoryViewTab.Month;
                PopoverLayoutState monthLayout = PopoverPresentationBuilder.Build(
                    provider.CurrentTelemetry,
                    provider.CurrentHistory,
                    activeTab,
                    theme,
                    options.DemoDate);
                await host.PushStateAsync(monthLayout, ackType: "tabDone").ConfigureAwait(true);
                double tabSwitchMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTabMonth);

                long tHover = BenchmarkCycleMetrics.StartTimestamp();
                int probedCount = await host.ProbeDayTooltipsAsync(TooltipDaySamples).ConfigureAwait(true);
                if (probedCount < TooltipDaySamples)
                {
                    throw new InvalidOperationException(
                        $"Expected at least {TooltipDaySamples} Month day tooltips, probed {probedCount}.");
                }
                double tooltipHoverMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tHover);

                long tTabOutages = BenchmarkCycleMetrics.StartTimestamp();
                activeTab = HistoryViewTab.OutageDays;
                PopoverLayoutState outagesLayout = PopoverPresentationBuilder.Build(
                    provider.CurrentTelemetry,
                    provider.CurrentHistory,
                    activeTab,
                    theme,
                    options.DemoDate);
                await host.PushStateAsync(outagesLayout, ackType: "tabDone").ConfigureAwait(true);
                tabSwitchMs += BenchmarkCycleMetrics.ElapsedMilliseconds(tTabOutages);

                long tTheme = BenchmarkCycleMetrics.StartTimestamp();
                theme = theme == PocThemeMode.Dark ? PocThemeMode.Light : PocThemeMode.Dark;
                PopoverLayoutState themedLayout = PopoverPresentationBuilder.Build(
                    provider.CurrentTelemetry,
                    provider.CurrentHistory,
                    activeTab,
                    theme,
                    options.DemoDate);
                await host.PushStateAsync(themedLayout, ackType: "themeDone").ConfigureAwait(true);
                double themeToggleMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTheme);

                long tClose = BenchmarkCycleMetrics.StartTimestamp();
                await host.CloseAndWaitForProcessExitAsync().ConfigureAwait(true);
                double closeMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tClose);

                cycles.Add(new CycleTimingRecord(
                    CycleIndex: i + 1,
                    OpenMs: Math.Round(openMs, 3),
                    TabSwitchMs: Math.Round(tabSwitchMs, 3),
                    TooltipHoverMs: Math.Round(tooltipHoverMs, 3),
                    ThemeToggleMs: Math.Round(themeToggleMs, 3),
                    CloseMs: Math.Round(closeMs, 3)));

                provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
                updateTray(provider.CurrentTelemetry);
            }

            (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory =
                await Task.Run(() => BenchmarkCycleMetrics.ForceGcAndSettleAsync(options.SettleSeconds)).ConfigureAwait(true);

            BenchmarkResultRecord result = BenchmarkCycleMetrics.BuildResult(
                framework: FrameworkName,
                renderMode: options.RenderMode,
                runMode: options.Mode,
                settleSeconds: options.SettleSeconds,
                cycles: cycles,
                preMemory: preMemory,
                postMemory: postMemory,
                notes: "Raw Microsoft.Web.WebView2 1.0.4370.26 on-demand create/dispose + BrowserProcessExited + ScottPlot SVG.");

            await BenchmarkCycleMetrics.WriteResultAsync(result, options.OutputPath).ConfigureAwait(true);
            exitApplication(0);
        }
        catch (Exception ex)
        {
            await host.CloseAndWaitForProcessExitAsync().ConfigureAwait(true);
            Console.Error.WriteLine(ex.ToString());

            int failedCycle = cycles.Count + 1;
            try
            {
                (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemoryOnError =
                    await Task.Run(() => BenchmarkCycleMetrics.ForceGcAndSettleAsync(options.SettleSeconds)).ConfigureAwait(true);
                string errorNotes = $"{ex.GetType().Name} on cycle {failedCycle}: {ex.Message}";
                BenchmarkResultRecord partialResult = BenchmarkCycleMetrics.BuildResult(
                    framework: FrameworkName,
                    renderMode: options.RenderMode,
                    runMode: options.Mode,
                    settleSeconds: options.SettleSeconds,
                    cycles: cycles,
                    preMemory: preMemory,
                    postMemory: postMemoryOnError,
                    notes: errorNotes);
                await BenchmarkCycleMetrics.WriteResultAsync(partialResult, options.OutputPath).ConfigureAwait(true);
            }
            catch (Exception writeEx)
            {
                Console.Error.WriteLine($"Failed to write partial benchmark result: {writeEx}");
            }

            exitApplication(1);
        }
    }
}
