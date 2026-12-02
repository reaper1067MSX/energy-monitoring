using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using VoltTray.Core.Telemetry;
using VoltTray.Poc.Baseline.Adapters;
using VoltTray.Poc.Baseline.Hosting;
using VoltTray.Poc.Baseline.Interop;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tray;
using CoreHistorySnapshot = VoltTray.Core.History.TelemetryHistorySnapshot;

namespace VoltTray.Poc.Baseline.Benchmark;

internal static class BaselineBenchmarkRunner
{
    private const string FrameworkName = "Baseline (Win32 + SkiaSharp)";
    private const int TooltipDaySamples = 5;

    [ThreadStatic]
    private static nint t_foundPopoverHwnd;

    [ThreadStatic]
    private static uint t_targetPid;

    public static async Task<int> RunStandbyAsync(
        BenchmarkRunnerOptions options,
        ITrayIconView trayIcon,
        SimulatedTelemetryProvider provider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(provider);

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();

        void ApplyTick()
        {
            UpsTelemetrySnapshot snap = provider.CurrentTelemetry;
            UpsTelemetry core = TelemetryBaselineMapper.ToCoreTelemetry(snap);
            trayIcon.UpdateIcon(core.State, core.BatteryPercentage, LayoutTokens.DefaultDpi);
            trayIcon.SetTooltip(PopoverPresentationBuilder.FormatTrayTooltip(snap));
        }

        ApplyTick();

        using var timerWindow = new MessageOnlyTimerWindow(
            options.IntervalMs,
            () =>
            {
                provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
                ApplyTick();
            });

        using MessageOnlyTimerWindow? stopWindow = options.DurationSeconds > 0
            ? new MessageOnlyTimerWindow(
                options.DurationSeconds * 1000,
                () => Win32MessagePump.PostQuit(0))
            : null;

        int exitCode = Win32MessagePump.Run();

        if (options.DurationSeconds > 0)
        {
            (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory =
                BenchmarkCycleMetrics.CaptureMemorySnapshot();
            BenchmarkResultRecord record = BenchmarkCycleMetrics.BuildResult(
                framework: FrameworkName,
                renderMode: options.RenderMode,
                runMode: options.Mode,
                settleSeconds: 0,
                cycles: [],
                preMemory: preMemory,
                postMemory: postMemory,
                notes: $"Standby run completed ({options.DurationSeconds}s, interval {options.IntervalMs}ms).");
            await BenchmarkCycleMetrics.WriteResultAsync(record, options.OutputPath).ConfigureAwait(false);
        }

        return exitCode;
    }

    public static async Task<int> RunBenchmarkCyclesAsync(
        BenchmarkRunnerOptions options,
        ITrayIconView trayIcon,
        IPopoverView popover,
        IScreenPlacementProvider placementProvider,
        SimulatedTelemetryProvider provider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(popover);
        ArgumentNullException.ThrowIfNull(placementProvider);
        ArgumentNullException.ThrowIfNull(provider);

        UpdateTrayFromProvider(trayIcon, provider);
        Win32MessagePump.DrainPendingMessages();

        (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = PlacementResolver.Resolve(trayIcon, placementProvider);
        var hitLayout = new PopoverHitTestLayout(LayoutTokens.PopoverWidth, LayoutTokens.PopoverCardHeight);
        (int x5Days, int y5Days) = CenterOf(hitLayout.HistoryTab5Days);
        (int xMonth, int yMonth) = CenterOf(hitLayout.HistoryTabMonth);
        (int xOutages, int yOutages) = CenterOf(hitLayout.HistoryTabOutages);
        (int X, int Y)[] monthDayPoints = BuildMonthDaySampleCenters(DateOnly.FromDateTime(DateTime.Now));

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) preMemory =
            BenchmarkCycleMetrics.CaptureMemorySnapshot();

        var cycles = new List<CycleTimingRecord>(options.CycleCount);
        UITheme currentTheme = WindowsThemeDetector.GetAppTheme();
        nint popoverHwnd = 0;

        for (int i = 0; i < options.CycleCount; i++)
        {
            if (i > 0)
            {
                Win32MessagePump.PumpForMilliseconds(Win32Constants.CycleDebounceDrainMs);
            }

            UpsTelemetrySnapshot snap = provider.CurrentTelemetry;
            UpsTelemetry coreTelemetry = TelemetryBaselineMapper.ToCoreTelemetry(snap);
            CoreHistorySnapshot coreHistory = TelemetryBaselineMapper.ToCoreHistory(provider.CurrentHistory);

            long tOpen = BenchmarkCycleMetrics.StartTimestamp();
            popover.Show(coreTelemetry, currentTheme, anchorRect, edge, workArea, coreHistory);
            if (!popover.IsVisible)
            {
                throw new InvalidOperationException($"Popover failed to open on cycle {i + 1} (debounce or visibility failure).");
            }

            if (popoverHwnd == 0)
            {
                popoverHwnd = FindOwnPopoverWindowHandle();
                if (popoverHwnd == 0)
                {
                    throw new InvalidOperationException("Failed to locate VoltTray_OptionCPopover HWND for current process.");
                }
            }

            Win32User32Methods.UpdateWindow(popoverHwnd);
            Win32MessagePump.DrainPendingMessages();
            double openMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tOpen);

            long tTab = BenchmarkCycleMetrics.StartTimestamp();
            ClickClientPoint(popoverHwnd, xMonth, yMonth);
            double tabSwitchMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTab);

            long tHover = BenchmarkCycleMetrics.StartTimestamp();
            for (int d = 0; d < monthDayPoints.Length; d++)
            {
                HoverClientPoint(popoverHwnd, monthDayPoints[d].X, monthDayPoints[d].Y);
            }
            double tooltipHoverMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tHover);

            long tOutages = BenchmarkCycleMetrics.StartTimestamp();
            ClickClientPoint(popoverHwnd, xOutages, yOutages);
            tabSwitchMs += BenchmarkCycleMetrics.ElapsedMilliseconds(tOutages);

            currentTheme = currentTheme == UITheme.Dark ? UITheme.Light : UITheme.Dark;
            long tTheme = BenchmarkCycleMetrics.StartTimestamp();
            popover.Show(coreTelemetry, currentTheme, anchorRect, edge, workArea, coreHistory);
            Win32User32Methods.UpdateWindow(popoverHwnd);
            Win32MessagePump.DrainPendingMessages();
            double themeToggleMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tTheme);

            // Reset back to 5 Days while still visible (outside tabSwitchMs) so the next cycle opens on 5 Days like the other POCs.
            ClickClientPoint(popoverHwnd, x5Days, y5Days);

            long tClose = BenchmarkCycleMetrics.StartTimestamp();
            popover.Hide();
            Win32MessagePump.DrainPendingMessages();
            double closeMs = BenchmarkCycleMetrics.ElapsedMilliseconds(tClose);

            cycles.Add(new CycleTimingRecord(
                CycleIndex: i + 1,
                OpenMs: Math.Round(openMs, 3),
                TabSwitchMs: Math.Round(tabSwitchMs, 3),
                TooltipHoverMs: Math.Round(tooltipHoverMs, 3),
                ThemeToggleMs: Math.Round(themeToggleMs, 3),
                CloseMs: Math.Round(closeMs, 3)));

            provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
            UpdateTrayFromProvider(trayIcon, provider);
        }

        Task<(long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes)> settleTask =
            Task.Run(() => BenchmarkCycleMetrics.ForceGcAndSettleAsync(options.SettleSeconds));
        while (!settleTask.IsCompleted)
        {
            Win32MessagePump.PumpForMilliseconds(Win32Constants.MessagePumpSliceMs);
        }

        (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory = await settleTask.ConfigureAwait(false);

        BenchmarkResultRecord result = BenchmarkCycleMetrics.BuildResult(
            framework: FrameworkName,
            renderMode: options.RenderMode,
            runMode: options.Mode,
            settleSeconds: options.SettleSeconds,
            cycles: cycles,
            preMemory: preMemory,
            postMemory: postMemory,
            notes: "Win32 + SkiaSharp production VoltTray.UI via AddVoltTrayUi(enableTaskbarPill: false, showTrayIcon: true).");

        await BenchmarkCycleMetrics.WriteResultAsync(result, options.OutputPath).ConfigureAwait(false);
        return 0;
    }

    private static void UpdateTrayFromProvider(ITrayIconView trayIcon, SimulatedTelemetryProvider provider)
    {
        UpsTelemetrySnapshot snap = provider.CurrentTelemetry;
        UpsTelemetry core = TelemetryBaselineMapper.ToCoreTelemetry(snap);
        trayIcon.UpdateIcon(core.State, core.BatteryPercentage, LayoutTokens.DefaultDpi);
        trayIcon.SetTooltip(PopoverPresentationBuilder.FormatTrayTooltip(snap));
    }

    private static (int X, int Y) CenterOf(ViewRect rect) =>
        ((rect.Left + rect.Right) / 2, (rect.Top + rect.Bottom) / 2);

    private static (int X, int Y)[] BuildMonthDaySampleCenters(DateOnly today)
    {
        int histInnerLeft = PocLayoutTokens.OuterMargin + PocLayoutTokens.SubCardPadding;
        int histInnerWidth = (PocLayoutTokens.PopoverWidth - (PocLayoutTokens.OuterMargin * 2)) - (PocLayoutTokens.SubCardPadding * 2);
        int historyTop = PocLayoutTokens.OuterMargin +
                         PocLayoutTokens.HeaderHeight +
                         PocLayoutTokens.SectionGap +
                         PocLayoutTokens.SubCardHeight +
                         PocLayoutTokens.SectionGap +
                         PocLayoutTokens.LoadBandHeight +
                         PocLayoutTokens.SectionGap;
        int historyBottom = historyTop + PocLayoutTokens.HistoryCardHeight;

        const int cols = 7;
        const float gap = 5f;
        float cellW = (histInnerWidth - (gap * (cols - 1))) / cols;
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        int startCol = ((int)firstOfMonth.DayOfWeek + (cols - 1)) % cols;
        int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        int rows = (startCol + daysInMonth + cols - 1) / cols;

        float gridTop = historyTop + 74f;
        float gridBottom = historyBottom - 44f - 10f;
        float availableH = Math.Max(40f, gridBottom - gridTop);
        float cellH = Math.Min(22f, (availableH - (gap * Math.Max(0, rows - 1))) / Math.Max(1, rows));

        var points = new (int X, int Y)[TooltipDaySamples];
        for (int day = 1; day <= TooltipDaySamples; day++)
        {
            int slotIndex = startCol + (day - 1);
            int row = slotIndex / cols;
            int col = slotIndex % cols;
            int left = (int)Math.Round(histInnerLeft + (col * (cellW + gap)));
            int top = (int)Math.Round(gridTop + (row * (cellH + gap)));
            int centerX = (int)Math.Round(left + (cellW / 2f));
            int centerY = (int)Math.Round(top + (cellH / 2f));
            points[day - 1] = (centerX, centerY);
        }

        return points;
    }

    private static nint PackClientPoint(int x, int y) =>
        (nint)(((y & 0xFFFF) << 16) | (x & 0xFFFF));

    private static void HoverClientPoint(nint hWnd, int x, int y)
    {
        Win32User32Methods.SendMessageW(hWnd, Win32Constants.WmMouseMove, 0, PackClientPoint(x, y));
        Win32MessagePump.DrainPendingMessages();
    }

    private static void ClickClientPoint(nint hWnd, int x, int y)
    {
        nint lParam = PackClientPoint(x, y);
        Win32User32Methods.SendMessageW(hWnd, Win32Constants.WmMouseMove, 0, lParam);
        Win32User32Methods.SendMessageW(hWnd, Win32Constants.WmLButtonDown, Win32Constants.MkLButton, lParam);
        Win32User32Methods.SendMessageW(hWnd, Win32Constants.WmLButtonUp, 0, lParam);
        Win32MessagePump.DrainPendingMessages();
    }

    private static unsafe nint FindOwnPopoverWindowHandle()
    {
        t_foundPopoverHwnd = 0;
        t_targetPid = (uint)Environment.ProcessId;
        Win32User32Methods.EnumWindows(&EnumWindowCallback, 0);
        return t_foundPopoverHwnd;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe int EnumWindowCallback(nint hWnd, nint lParam)
    {
        _ = Win32User32Methods.GetWindowThreadProcessId(hWnd, out uint pid);
        if (pid != t_targetPid)
        {
            return 1;
        }

        char* buffer = stackalloc char[128];
        int length = Win32User32Methods.GetClassNameW(hWnd, buffer, 128);
        if (length <= 0)
        {
            return 1;
        }

        var className = new ReadOnlySpan<char>(buffer, length);
        if (className.SequenceEqual(Win32Constants.PopoverWindowClass.AsSpan()))
        {
            t_foundPopoverHwnd = hWnd;
            return 0;
        }

        return 1;
    }
}
