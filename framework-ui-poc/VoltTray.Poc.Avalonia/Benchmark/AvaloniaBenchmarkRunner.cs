using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;
using VoltTray.Poc.Avalonia.Tray;
using VoltTray.Poc.Avalonia.ViewModels;
using VoltTray.Poc.Avalonia.Views;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Avalonia.Benchmark;

internal static class AvaloniaBenchmarkRunner
{
    private const string FrameworkName = "Avalonia UI 12.2.1";
    private const int TooltipDaySamples = 5;

    public static async Task RunStandbyAsync(
        BenchmarkRunnerOptions options,
        SimulatedTelemetryProvider provider,
        TrayIcon trayIcon,
        TrayIconRenderer iconRenderer,
        NativeMenuItem muteMenuItem,
        Action cleanupAndShutdown)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(iconRenderer);
        ArgumentNullException.ThrowIfNull(muteMenuItem);
        ArgumentNullException.ThrowIfNull(cleanupAndShutdown);

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();

        UpdateTray(provider.CurrentTelemetry, trayIcon, iconRenderer, muteMenuItem);

        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(options.IntervalMs)
        };
        timer.Tick += (_, _) =>
        {
            provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
            UpdateTray(provider.CurrentTelemetry, trayIcon, iconRenderer, muteMenuItem);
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
            notes: $"Avalonia standby run completed ({options.DurationSeconds}s, interval {options.IntervalMs}ms).");

        await BenchmarkCycleMetrics.WriteResultAsync(result, options.OutputPath).ConfigureAwait(true);
        cleanupAndShutdown();
    }

    public static async Task RunBenchmarkCyclesAsync(
        BenchmarkRunnerOptions options,
        SimulatedTelemetryProvider provider,
        TrayIcon trayIcon,
        TrayIconRenderer iconRenderer,
        NativeMenuItem muteMenuItem,
        Application application,
        Action<PocThemeMode> applyThemeVariant,
        Action<int> shutdownWithCode)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(iconRenderer);
        ArgumentNullException.ThrowIfNull(muteMenuItem);
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(applyThemeVariant);
        ArgumentNullException.ThrowIfNull(shutdownWithCode);

        PopoverWindow? popover = null;
        try
        {
            UpdateTray(provider.CurrentTelemetry, trayIcon, iconRenderer, muteMenuItem);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            PocThemeMode currentTheme = application.RequestedThemeVariant == ThemeVariant.Light
                ? PocThemeMode.Light
                : PocThemeMode.Dark;

            var viewModel = new PopoverViewModel(
                provider,
                options.DemoDate,
                currentTheme,
                applyThemeVariant);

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
                await WaitForFrameAsync(popover);
                double openMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tOpen);

                long tTab = BenchmarkCycleMetrics.StartTimestamp();
                viewModel.SetActiveTab(HistoryViewTab.Month);
                await WaitForFrameAsync(popover);
                double tabSwitchMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTab);

                IReadOnlyList<Control> dayTargets = popover.GetMonthDayTooltipTargets(TooltipDaySamples);
                if (dayTargets.Count < TooltipDaySamples)
                {
                    throw new InvalidOperationException($"Expected at least {TooltipDaySamples} Month day cells, found {dayTargets.Count}.");
                }

                long tHover = BenchmarkCycleMetrics.StartTimestamp();
                for (int d = 0; d < dayTargets.Count; d++)
                {
                    Control cell = dayTargets[d];
                    ToolTip.SetIsOpen(cell, true);
                    await WaitForFrameAsync(popover);
                    ToolTip.SetIsOpen(cell, false);
                }
                double tooltipHoverMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tHover);

                long tOutages = BenchmarkCycleMetrics.StartTimestamp();
                viewModel.SetActiveTab(HistoryViewTab.OutageDays);
                await WaitForFrameAsync(popover);
                tabSwitchMs += BenchmarkCycleMetrics.ElapsedMilliseconds(tOutages);

                long tTheme = BenchmarkCycleMetrics.StartTimestamp();
                viewModel.ToggleTheme();
                await WaitForFrameAsync(popover);
                double themeToggleMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTheme);

                long tClose = BenchmarkCycleMetrics.StartTimestamp();
                popover.Hide();
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                double closeMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tClose);

                cycles.Add(new CycleTimingRecord(
                    CycleIndex: i + 1,
                    OpenMs: Math.Round(openMs, 3),
                    TabSwitchMs: Math.Round(tabSwitchMs, 3),
                    TooltipHoverMs: Math.Round(tooltipHoverMs, 3),
                    ThemeToggleMs: Math.Round(themeToggleMs, 3),
                    CloseMs: Math.Round(closeMs, 3)));

                provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
                UpdateTray(provider.CurrentTelemetry, trayIcon, iconRenderer, muteMenuItem);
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
                notes: $"Avalonia Fluent2 + ScottPlot.Avalonia Layout A ({options.RenderMode} rendering).");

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

    public static void UpdateTray(
        UpsTelemetrySnapshot telemetry,
        TrayIcon trayIcon,
        TrayIconRenderer iconRenderer,
        NativeMenuItem muteMenuItem)
    {
        bool isLightTaskbar = ThemePreferenceReader.IsLightTaskbar();
        trayIcon.Icon = iconRenderer.GetOrRenderIcon(telemetry.State, telemetry.BatteryPercentage, isLightTaskbar, 24);
        trayIcon.ToolTipText = PopoverPresentationBuilder.FormatTrayTooltip(telemetry);
        muteMenuItem.Header = telemetry.IsBeeperMuted ? PocCopyTokens.UnmuteAlarmLabel : PocCopyTokens.MuteAlarmLabel;
    }

    private static Task WaitForFrameAsync(Window window)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.UIThread.Post(() =>
        {
            window.RequestAnimationFrame(_ =>
                Dispatcher.UIThread.Post(() => tcs.TrySetResult(), DispatcherPriority.Background));
        }, DispatcherPriority.Loaded);
        return tcs.Task;
    }
}
