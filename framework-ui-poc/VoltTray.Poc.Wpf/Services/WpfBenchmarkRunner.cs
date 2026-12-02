using System.Windows;
using System.Windows.Threading;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.Wpf.ViewModels;
using VoltTray.Poc.Wpf.Views;

namespace VoltTray.Poc.Wpf.Services;

internal static class WpfBenchmarkRunner
{
    private const string FrameworkName = "WPF (.NET 10 Fluent)";
    private const int TooltipDaySamples = 5;

    public static async Task RunStandbyAsync(
        BenchmarkRunnerOptions options,
        SimulatedTelemetryProvider provider,
        TrayIconService trayIcon,
        WpfThemeService themeService,
        Action cleanupAndShutdown)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(themeService);
        ArgumentNullException.ThrowIfNull(cleanupAndShutdown);

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();

        trayIcon.Update(provider.CurrentTelemetry, themeService.CurrentMode);

        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(options.IntervalMs)
        };
        timer.Tick += (_, _) =>
        {
            provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
            trayIcon.Update(provider.CurrentTelemetry, themeService.CurrentMode);
        };
        timer.Start();

        if (options.DurationSeconds <= 0)
        {
            return;
        }

        await Task.Delay(TimeSpan.FromSeconds(options.DurationSeconds)).ConfigureAwait(true);
        timer.Stop();

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();

        BenchmarkResultRecord result = BenchmarkCycleMetrics.BuildResult(
            framework: FrameworkName,
            renderMode: options.RenderMode,
            runMode: options.Mode,
            settleSeconds: 0,
            cycles: [],
            preMemory: preMemory,
            postMemory: postMemory,
            notes: $"WPF (.NET 10 Fluent) standby run completed ({options.DurationSeconds}s, interval {options.IntervalMs}ms).");

        await BenchmarkCycleMetrics.WriteResultAsync(result, options.OutputPath).ConfigureAwait(true);
        cleanupAndShutdown();
    }

    public static async Task RunBenchmarkCyclesAsync(
        BenchmarkRunnerOptions options,
        SimulatedTelemetryProvider provider,
        TrayIconService trayIcon,
        WpfThemeService themeService,
        Action<int> shutdownWithCode)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(themeService);
        ArgumentNullException.ThrowIfNull(shutdownWithCode);

        PopoverWindow? popover = null;
        try
        {
            trayIcon.Update(provider.CurrentTelemetry, themeService.CurrentMode);
            await Application.Current.Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.Background);

            var viewModel = new PopoverViewModel(
                provider,
                options.DemoDate,
                themeService.CurrentMode,
                mode =>
                {
                    themeService.ApplyTheme(mode);
                    trayIcon.Update(provider.CurrentTelemetry, mode);
                });

            popover = new PopoverWindow
            {
                SuppressAutoHide = true,
                ShowActivated = false
            };
            popover.AttachViewModel(viewModel);
            popover.PositionNearWorkAreaBottomRight();

            (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
                BenchmarkCycleMetrics.CaptureMemorySnapshot();

            var cycles = new List<CycleTimingRecord>(options.CycleCount);
            for (int i = 0; i < options.CycleCount; i++)
            {
                viewModel.SetActiveTab(HistoryViewTab.FiveDays);

                long tOpen = BenchmarkCycleMetrics.StartTimestamp();
                popover.Show();
                await WaitForRenderAsync(popover.Dispatcher).ConfigureAwait(true);
                double openMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tOpen);

                long tTabMonth = BenchmarkCycleMetrics.StartTimestamp();
                viewModel.SetActiveTab(HistoryViewTab.Month);
                await WaitForRenderAsync(popover.Dispatcher).ConfigureAwait(true);
                double tabSwitchMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTabMonth);

                long tHover = BenchmarkCycleMetrics.StartTimestamp();
                int probedCount = await popover.ProbeMonthTooltipsAsync(TooltipDaySamples).ConfigureAwait(true);
                if (probedCount < TooltipDaySamples)
                {
                    throw new InvalidOperationException(
                        $"Expected at least {TooltipDaySamples} Month day tooltips, probed {probedCount}.");
                }
                double tooltipHoverMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tHover);

                long tTabOutages = BenchmarkCycleMetrics.StartTimestamp();
                viewModel.SetActiveTab(HistoryViewTab.OutageDays);
                await WaitForRenderAsync(popover.Dispatcher).ConfigureAwait(true);
                tabSwitchMs += BenchmarkCycleMetrics.ElapsedMilliseconds(tTabOutages);

                long tTheme = BenchmarkCycleMetrics.StartTimestamp();
                viewModel.ToggleTheme();
                await WaitForRenderAsync(popover.Dispatcher).ConfigureAwait(true);
                double themeToggleMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTheme);

                long tClose = BenchmarkCycleMetrics.StartTimestamp();
                popover.Hide();
                await WaitForRenderAsync(popover.Dispatcher).ConfigureAwait(true);
                double closeMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tClose);

                cycles.Add(new CycleTimingRecord(
                    CycleIndex: i + 1,
                    OpenMs: Math.Round(openMs, 3),
                    TabSwitchMs: Math.Round(tabSwitchMs, 3),
                    TooltipHoverMs: Math.Round(tooltipHoverMs, 3),
                    ThemeToggleMs: Math.Round(themeToggleMs, 3),
                    CloseMs: Math.Round(closeMs, 3)));

                provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
                trayIcon.Update(provider.CurrentTelemetry, themeService.CurrentMode);
                viewModel.RefreshFromProvider();
            }

            popover.Close();
            popover = null;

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
                notes: "WPF .NET 10 Fluent ThemeMode + DynamicResource + ScottPlot.WPF (SkiaSharp CPU SKElement) + H.NotifyIcon.Wpf.");

            await BenchmarkCycleMetrics.WriteResultAsync(result, options.OutputPath).ConfigureAwait(true);
            shutdownWithCode(0);
        }
        catch (Exception ex)
        {
            popover?.Close();
            Console.Error.WriteLine(ex.ToString());
            shutdownWithCode(1);
        }
    }

    private static async Task WaitForRenderAsync(Dispatcher dispatcher)
    {
        await dispatcher.InvokeAsync(static () => { }, DispatcherPriority.Render);
    }
}
