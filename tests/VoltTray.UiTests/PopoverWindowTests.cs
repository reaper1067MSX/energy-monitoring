using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using VoltTray.Core.Battery;
using VoltTray.Core.History;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Hosting;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UiTests;

public sealed class PopoverWindowTests
{
    private sealed class FakeTransparencyProvider(bool enabled) : ITransparencyStatusProvider
    {
        public bool IsEnabled { get; set; } = enabled;
        public bool IsTransparencyEnabled() => IsEnabled;
    }

    private static readonly ViewRect DefaultIconRect = new(1800, 1044, 1824, 1068);
    private static readonly ViewRect DefaultWorkArea = new(0, 0, 1920, 1040);

    [AvaloniaFact]
    public void AvaloniaPopoverView_LazyLifecycle_DoesNotCreateWindowBeforeShow_AndClosesOnHideAndEscape()
    {
        DateTimeOffset now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        long tickMs = 1000;

        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            new FakeTransparencyProvider(true),
            clock: () => now,
            tickClock: () => tickMs,
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        Assert.False(view.IsVisible);
        Assert.False(view.HasActiveWindow);
        Assert.Null(view.CurrentWindow);

        int selfTestCount = 0;
        int beeperCount = 0;
        view.OnSelfTestRequested += () => selfTestCount++;
        view.OnToggleBeeperRequested += () => beeperCount++;

        view.Show(CreateTelemetry(), UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.IsVisible);
        Assert.True(view.HasActiveWindow);
        Assert.NotNull(view.CurrentWindow);
        Assert.Equal(LayoutTokens.PopoverWidth, view.CurrentWindow.Width);
        Assert.Equal(LayoutTokens.PopoverCardHeight, view.CurrentWindow.CardRootBorder.MinHeight);
        Assert.Equal(new CornerRadius(LayoutTokens.RadiusLg), view.CurrentWindow.CardRootBorder.CornerRadius);
        Assert.Equal(LayoutTokens.ActionButtonHeight, view.CurrentWindow.SelfTestButton.Bounds.Height);

        view.CurrentViewModel!.SelfTestCommand.Execute(null);
        view.CurrentViewModel.ToggleBeeperCommand.Execute(null);
        Assert.Equal(1, selfTestCount);
        Assert.Equal(1, beeperCount);

        view.CurrentWindow.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.IsVisible);
        Assert.False(view.HasActiveWindow);
        Assert.Null(view.CurrentWindow);

        now = now.AddMilliseconds(500);
        tickMs += 500;
        view.Show(CreateTelemetry(), UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.IsVisible);
        Assert.True(view.HasActiveWindow);

        view.Hide();
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.IsVisible);
        Assert.False(view.HasActiveWindow);
        Assert.Null(view.CurrentWindow);
    }

    [AvaloniaFact]
    public void AvaloniaPopoverView_Debounce350Ms_AndShowGracePeriod250Ms_WorkDeterministically()
    {
        DateTimeOffset now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
        long tickMs = 1000;

        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            new FakeTransparencyProvider(true),
            clock: () => now,
            tickClock: () => tickMs,
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        UpsTelemetry telemetry = CreateTelemetry();

        view.Show(telemetry, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.IsVisible);
        Assert.True(view.HasActiveWindow);

        now = now.AddMilliseconds(100);
        view.Hide();
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.IsVisible);
        Assert.False(view.HasActiveWindow);

        // +100 ms after Hide (< 350 ms debounce): must remain hidden with no window allocated
        now = now.AddMilliseconds(100);
        view.Show(telemetry, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.IsVisible);
        Assert.False(view.HasActiveWindow);

        // +400 ms after Hide (>= 350 ms debounce): opens cleanly
        now = now.AddMilliseconds(300);
        tickMs = 2000;
        view.Show(telemetry, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.IsVisible);
        Assert.True(view.HasActiveWindow);

        // Deactivate at +100 ms (< 250 ms grace): stays open
        tickMs = 2100;
        view.HandleDeactivated();
        Dispatcher.UIThread.RunJobs();
        Assert.True(view.IsVisible);
        Assert.True(view.HasActiveWindow);

        // Deactivate at +300 ms (>= 250 ms grace): closes and detaches
        tickMs = 2300;
        view.HandleDeactivated();
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.IsVisible);
        Assert.False(view.HasActiveWindow);
    }

    [AvaloniaTheory]
    [InlineData(TaskbarEdge.Bottom, 1.0)]
    [InlineData(TaskbarEdge.Bottom, 1.25)]
    [InlineData(TaskbarEdge.Bottom, 1.5)]
    [InlineData(TaskbarEdge.Bottom, 2.0)]
    [InlineData(TaskbarEdge.Top, 1.25)]
    [InlineData(TaskbarEdge.Left, 1.5)]
    [InlineData(TaskbarEdge.Right, 2.0)]
    public void AvaloniaPopoverView_Placement_HandlesAllTaskbarEdges_AndMixedDpiScaling(
        TaskbarEdge edge,
        double scaling)
    {
        var workArea = edge switch
        {
            TaskbarEdge.Top => new ViewRect(0, 60, 3840, 2160),
            TaskbarEdge.Left => new ViewRect(80, 0, 3840, 2160),
            TaskbarEdge.Right => new ViewRect(0, 0, 3760, 2160),
            _ => new ViewRect(0, 0, 3840, 2100)
        };

        var iconRect = edge switch
        {
            TaskbarEdge.Top => new ViewRect(3500, 12, 3532, 44),
            TaskbarEdge.Left => new ViewRect(16, 1900, 48, 1932),
            TaskbarEdge.Right => new ViewRect(3780, 1900, 3812, 1932),
            _ => new ViewRect(3500, 2116, 3532, 2148)
        };

        ViewRect bounds = PopoverPlacementCalculator.CalculateScaled(
            iconRect,
            edge,
            workArea,
            LayoutTokens.PopoverWidth,
            LayoutTokens.PopoverCardHeight,
            scaling);

        int expectedWidth = (int)Math.Round(LayoutTokens.PopoverWidth * scaling);
        int expectedHeight = (int)Math.Round(LayoutTokens.PopoverCardHeight * scaling);
        int expectedMargin = (int)Math.Round(LayoutTokens.PopoverEdgeMarginPx * scaling);

        Assert.Equal(expectedWidth, bounds.Width);
        Assert.Equal(expectedHeight, bounds.Height);
        Assert.True(bounds.Left >= workArea.Left + expectedMargin);
        Assert.True(bounds.Right <= workArea.Right - expectedMargin);
        Assert.True(bounds.Top >= workArea.Top + expectedMargin);
        Assert.True(bounds.Bottom <= workArea.Bottom - expectedMargin);

        switch (edge)
        {
            case TaskbarEdge.Bottom:
                Assert.True(bounds.Bottom <= iconRect.Top - expectedMargin);
                break;
            case TaskbarEdge.Top:
                Assert.True(bounds.Top >= iconRect.Bottom + expectedMargin);
                break;
            case TaskbarEdge.Left:
                Assert.True(bounds.Left >= iconRect.Right + expectedMargin);
                break;
            case TaskbarEdge.Right:
                Assert.True(bounds.Right <= iconRect.Left - expectedMargin);
                break;
        }
    }

    [AvaloniaFact]
    public void PopoverWindow_RendersFaultRefAndTempSimultaneously_WithHistoryEvents()
    {
        DateTimeOffset now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
        DateOnly today = DateOnly.FromDateTime(now.LocalDateTime);
        TelemetryHistorySnapshot history = CreateSampleHistory(today, now);
        UpsTelemetry telemetry = CreateTelemetry() with
        {
            FaultReferenceVoltageAc = 98.5,
            TemperatureCelsius = 27.5
        };

        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            new FakeTransparencyProvider(true),
            clock: () => now,
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        view.Show(telemetry, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history);
        Dispatcher.UIThread.RunJobs();

        AvaloniaPopoverViewModel vm = view.CurrentViewModel!;
        Assert.True(vm.HasFaultReference);
        Assert.True(vm.HasTemperature);
        Assert.Equal("98.5 V", vm.FaultReferenceText);
        Assert.Equal("27.5 °C", vm.TemperatureText);
        Assert.Equal("2 AVR · 1 Out", vm.GridEventsText);

        PopoverWindow window = view.CurrentWindow!;
        Grid? faultRow = window.FindControl<Grid>("FaultReferenceRow");
        Grid? tempRow = window.FindControl<Grid>("TemperatureRow");
        Assert.NotNull(faultRow);
        Assert.NotNull(tempRow);
        Assert.True(faultRow.IsVisible);
        Assert.True(tempRow.IsVisible);
        Assert.True(faultRow.Bounds.Height > 0 && faultRow.Bounds.Width > 0);
        Assert.True(tempRow.Bounds.Height > 0 && tempRow.Bounds.Width > 0);

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.True(frame.PixelSize.Width >= LayoutTokens.PopoverWidth);
        Assert.True(frame.PixelSize.Height > 0);

        view.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void PopoverWindow_SwitchesTabs_FiveDaysMonthOutages_AndRendersDistinctFrames()
    {
        DateTimeOffset now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        DateOnly today = DateOnly.FromDateTime(now.LocalDateTime);
        TelemetryHistorySnapshot history = CreateSampleHistory(today, now);

        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            new FakeTransparencyProvider(true),
            clock: () => now,
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        view.Show(CreateTelemetry(), UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history);
        Dispatcher.UIThread.RunJobs();

        PopoverWindow window = view.CurrentWindow!;
        AvaloniaPopoverViewModel vm = view.CurrentViewModel!;

        Assert.True(vm.IsFiveDaysVisible);
        Assert.Equal(5, vm.FiveDaySlotItems.Count);
        Assert.All(vm.FiveDaySlotItems, slot =>
        {
            if (slot.IsPcOff)
            {
                Assert.Equal(0.0, slot.BarHeight);
            }
            else
            {
                Assert.True(slot.BarHeight > 0.0);
            }
        });
        using WriteableBitmap? fiveDaysFrame = window.CaptureRenderedFrame();
        Assert.NotNull(fiveDaysFrame);

        vm.SelectMonthCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.IsMonthVisible);
        Assert.False(vm.IsFiveDaysVisible);
        Assert.Equal(DateTime.DaysInMonth(today.Year, today.Month), vm.MonthDayItems.Count);
        Assert.True(vm.MonthRows >= 4);
        using WriteableBitmap? monthFrame = window.CaptureRenderedFrame();
        Assert.NotNull(monthFrame);

        vm.SelectOutagesCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.IsOutagesVisible);
        Assert.False(vm.IsMonthVisible);
        Assert.False(vm.HasNoOutages);
        Assert.False(vm.HasPeriodKpis);
        Assert.Single(vm.OutageItems);
        using WriteableBitmap? outagesFrame = window.CaptureRenderedFrame();
        Assert.NotNull(outagesFrame);

        List<Color> fiveDaysPixels = FramebufferPixelReader.ReadRegionPixels(
            fiveDaysFrame, new PixelRect(0, 0, fiveDaysFrame.PixelSize.Width, fiveDaysFrame.PixelSize.Height));
        List<Color> monthPixels = FramebufferPixelReader.ReadRegionPixels(
            monthFrame, new PixelRect(0, 0, monthFrame.PixelSize.Width, monthFrame.PixelSize.Height));
        List<Color> outagesPixels = FramebufferPixelReader.ReadRegionPixels(
            outagesFrame, new PixelRect(0, 0, outagesFrame.PixelSize.Width, outagesFrame.PixelSize.Height));

        Assert.True(HasPixelDifference(fiveDaysPixels, monthPixels));
        Assert.True(HasPixelDifference(monthPixels, outagesPixels));
        Assert.True(HasPixelDifference(fiveDaysPixels, outagesPixels));

        view.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void PopoverWindow_OperationalStates_AndEnEsLocalization_RenderExpectedVariants()
    {
        DateTimeOffset now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        DateOnly today = DateOnly.FromDateTime(now.LocalDateTime);
        TelemetryHistorySnapshot history = CreateSampleHistory(today, now);
        CultureInfo activeCulture = CultureInfo.GetCultureInfo("en-US");

        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            new FakeTransparencyProvider(true),
            clock: () => now,
            cultureProvider: () => activeCulture);

        int resumeCount = 0;
        int themeToggleCount = 0;
        int retryUsbCount = 0;
        int openSettingsCount = 0;
        view.OnResumeMonitoringRequested += () => resumeCount++;
        view.OnThemeToggleRequested += () => themeToggleCount++;
        view.OnRetryUsbScanRequested += () => retryUsbCount++;
        view.OnSettingsRequested += () => openSettingsCount++;

        // 1. OnBattery + DryRun + Shutdown ETA in EN
        UpsTelemetry onBattery = CreateTelemetry() with
        {
            State = UpsOperationalState.OnBattery,
            InputVoltageAc = 0.0,
            BatteryPercentage = 72,
            EstimatedRuntimeMinutes = 14
        };
        view.Show(onBattery, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history, isDryRun: true, pausedMinutesRemaining: null, criticalShutdownPercentThreshold: 20);
        Dispatcher.UIThread.RunJobs();

        AvaloniaPopoverViewModel vm = view.CurrentViewModel!;
        PopoverWindow window = view.CurrentWindow!;
        Assert.True(vm.IsDryRun);
        Assert.Equal(LocalizationConstants.StatusDryRunBadgeEn, vm.DryRunBadgeLabel);
        Assert.Equal(LocalizationConstants.CardDryRunBannerEn, vm.DryRunBannerText);
        Assert.True(vm.IsOperationalBannerVisible);
        Assert.Equal(LocalizationConstants.CardOnBatteryBannerEn, vm.OperationalBannerText);
        Assert.Equal(LocalizationConstants.GridSectionEn, vm.GridSectionTitle);
        Assert.Equal(LocalizationConstants.FaultRefLabelEn, vm.FaultRefLabel);
        Assert.Equal(LocalizationConstants.HistoryTab5DaysLabel, vm.Tab5DaysLabel);
        Assert.True(vm.HasShutdownEta);
        Assert.Contains("20%", vm.ShutdownEtaText, StringComparison.Ordinal);
        Assert.True(window.ShutdownEtaRow.IsVisible);

        // When AutoShutdown is disabled (threshold == null), Shutdown ETA must hide
        view.Show(onBattery, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history, isDryRun: false, pausedMinutesRemaining: null, criticalShutdownPercentThreshold: null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.HasShutdownEta);
        Assert.False(window.ShutdownEtaRow.IsVisible);

        window.ThemeToggleBtn.Command!.Execute(null);
        Assert.Equal(1, themeToggleCount);

        // 2. BatteryLow
        view.Show(onBattery with { State = UpsOperationalState.BatteryLow, BatteryPercentage = 12 }, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history);
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.IsOperationalBannerVisible);
        Assert.Equal(LocalizationConstants.CardBatteryLowBannerEn, vm.OperationalBannerText);

        // 3. ChargingAvr
        view.Show(CreateTelemetry() with { State = UpsOperationalState.ChargingAvr, InputVoltageAc = 96.4, OutputVoltageAc = 116.2 }, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history);
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.IsOperationalBannerVisible);
        Assert.Equal(LocalizationConstants.ModeAvrEn, vm.RegulationModeText);
        Assert.Equal(LocalizationConstants.StatusAvrEn, vm.StatusLabel);

        // 4. Fault
        view.Show(CreateTelemetry() with { State = UpsOperationalState.Fault }, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history);
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.IsOperationalBannerVisible);
        Assert.Equal(LocalizationConstants.CardFaultBannerEn, vm.OperationalBannerText);

        // 5. CommunicationsLost
        view.Show(CreateTelemetry() with { State = UpsOperationalState.CommunicationsLost }, UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history);
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.IsOperationalBannerVisible);
        Assert.True(vm.IsNoCommBanner);
        Assert.True(vm.IsNoCommState);
        Assert.False(window.SplitCockpitGrid.IsVisible);
        Assert.True(window.NoCommCard.IsVisible);
        Assert.Equal(LocalizationConstants.CardNoCommBannerEn, vm.OperationalBannerText);
        Assert.Equal(LocalizationConstants.UnavailablePlaceholder, vm.InputVoltageText);
        Assert.Equal(LocalizationConstants.UnavailablePlaceholder, vm.BatteryVoltageText);
        Assert.False(vm.CanRunSelfTest);
        Assert.False(vm.CanToggleBeeper);
        Assert.Equal(5, vm.FiveDaySlotItems.Count);
        window.RetryUsbScanButton.Command!.Execute(null);
        window.OpenSettingsButton.Command!.Execute(null);
        Assert.Equal(1, retryUsbCount);
        Assert.Equal(1, openSettingsCount);

        // 6. Paused + ES localization + Resume command
        activeCulture = CultureInfo.GetCultureInfo("es-ES");
        view.Show(
            CreateTelemetry() with { State = UpsOperationalState.Paused },
            UITheme.Light,
            DefaultIconRect,
            TaskbarEdge.Bottom,
            DefaultWorkArea,
            history,
            isDryRun: true,
            pausedMinutesRemaining: 12);
        Dispatcher.UIThread.RunJobs();

        Assert.True(vm.IsPausedBannerVisible);
        Assert.Contains("12", vm.PausedBannerText, StringComparison.Ordinal);
        Assert.Equal(LocalizationConstants.CardPausedResumeEs, vm.PausedResumeLabel);
        Assert.Equal(LocalizationConstants.StatusDryRunBadgeEs, vm.DryRunBadgeLabel);
        Assert.Equal(LocalizationConstants.FaultRefLabelEs, vm.FaultRefLabel);
        Assert.Equal(LocalizationConstants.GridSectionEs, vm.GridSectionTitle);
        Assert.Equal(LocalizationConstants.HistoryTab5DaysLabelEs, vm.Tab5DaysLabel);
        Assert.Equal(LocalizationConstants.HistoryTabOutagesLabelEs, vm.TabOutagesLabel);
        Assert.Equal(["L", "M", "X", "J", "V", "S", "D"], vm.WeekdayHeaders);

        vm.ResumeMonitoringCommand.Execute(null);
        Assert.Equal(1, resumeCount);

        view.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void AvaloniaPopoverView_SolidFallback_UsesOpaqueSurfaceWhenTransparencyDisabled()
    {
        var transparency = new FakeTransparencyProvider(enabled: false);
        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            transparency,
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        view.Show(CreateTelemetry(), UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();

        AvaloniaPopoverViewModel vm = view.CurrentViewModel!;
        PopoverWindow window = view.CurrentWindow!;
        Assert.False(vm.UseTransparentSurface);

        var darkSurfaceBrush = Assert.IsAssignableFrom<ISolidColorBrush>(vm.CardSurfaceBrush);
        Assert.Equal(byte.MaxValue, darkSurfaceBrush.Color.A);
        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.Surface), darkSurfaceBrush.Color);

        using (WriteableBitmap? darkFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(darkFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                darkFrame,
                new PixelRect(0, 0, darkFrame.PixelSize.Width, darkFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(DarkThemeTokens.Palette.Surface));
        }

        view.Show(CreateTelemetry(), UITheme.Light, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();

        var lightSurfaceBrush = Assert.IsAssignableFrom<ISolidColorBrush>(vm.CardSurfaceBrush);
        Assert.Equal(byte.MaxValue, lightSurfaceBrush.Color.A);
        Assert.Equal(Color.Parse(LightThemeTokens.Palette.Surface), lightSurfaceBrush.Color);

        using (WriteableBitmap? lightFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(lightFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                lightFrame,
                new PixelRect(0, 0, lightFrame.PixelSize.Width, lightFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(LightThemeTokens.Palette.Surface));
        }

        // Verify ApplyTransparency(true) selects translucent AcrylicSurfaceBrush
        vm.ApplyTransparency(true);
        var translucentLight = Assert.IsAssignableFrom<ISolidColorBrush>(vm.CardSurfaceBrush);
        Assert.Equal(PopoverLayoutConstants.AcrylicLightSurfaceAlpha, translucentLight.Color.A);

        view.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void AvaloniaPopoverView_MemoryRecovery_AfterOpenAndCloseCycle()
    {
        DateTimeOffset now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        DateOnly today = DateOnly.FromDateTime(now.LocalDateTime);
        TelemetryHistorySnapshot history = CreateSampleHistory(today, now);

        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            new FakeTransparencyProvider(true),
            clock: () => now,
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        long baselineManagedBytes = GC.GetTotalMemory(forceFullCollection: true);

        for (int cycle = 0; cycle < 3; cycle++)
        {
            OpenExerciseAndClosePopover(view, history);
            now = now.AddSeconds(2);
        }

        for (int i = 0; i < 3; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs(null);
            GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }

        Assert.False(view.IsVisible);
        Assert.False(view.HasActiveWindow);
        Assert.Null(view.CurrentWindow);
        Assert.Null(view.CurrentViewModel);

        long afterCloseManagedBytes = GC.GetTotalMemory(forceFullCollection: true);
        long managedDeltaBytes = afterCloseManagedBytes - baselineManagedBytes;
        Assert.True(
            managedDeltaBytes < 25L * 1024 * 1024,
            $"Managed memory delta after 3 Popover open/close cycles exceeded 25 MB: {managedDeltaBytes / (1024.0 * 1024.0):F2} MB");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void OpenExerciseAndClosePopover(
        AvaloniaPopoverView view,
        TelemetryHistorySnapshot history)
    {
        view.Show(CreateTelemetry(), UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea, history);
        Dispatcher.UIThread.RunJobs();

        AvaloniaPopoverViewModel vm = view.CurrentViewModel!;
        vm.SelectMonthCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        vm.SelectOutagesCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        vm.SelectFiveDaysCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        view.Hide();
        Dispatcher.UIThread.RunJobs();
    }

    private static UpsTelemetry CreateTelemetry() =>
        UpsTelemetry.CreateDefault() with
        {
            FaultReferenceVoltageAc = 98.5,
            TemperatureCelsius = 27.5,
            LoadPercentage = 18,
            ActiveLoadWatts = 216,
            BankSpec = new BatteryBankSpec(SeriesBatteryCount: 2, NominalVoltageDc: 24.0, RatedCapacityAh: 9.0, Label: "Forza FX-2200 LCD")
        };

    private static TelemetryHistorySnapshot CreateSampleHistory(DateOnly today, DateTimeOffset now) =>
        new(
            TodayEnergyKwh: 1.8,
            SessionPeakWatts: 412,
            TodayMinInputAc: 115.0,
            TodayMaxInputAc: 121.0,
            TodayAvrCount: 2,
            TodayOutageCount: 1,
            RecentDays:
            [
                new DailyTelemetrySummary(today.AddDays(-3), 2.1, 380, 114.0, 120.0, 0, 0, 0),
                new DailyTelemetrySummary(today.AddDays(-2), 3.4, 540, 112.0, 122.0, 2, 0, 0),
                new DailyTelemetrySummary(today, 1.8, 412, 115.0, 121.0, 2, 1, 180)
            ],
            RecentOutages:
            [
                new PowerOutageEvent(now.AddHours(-2), 180, 24.6, 2)
            ]);

    private static bool HasPixelDifference(List<Color> first, List<Color> second)
    {
        if (first.Count != second.Count)
        {
            return true;
        }

        for (int i = 0; i < first.Count; i++)
        {
            if (first[i] != second[i])
            {
                return true;
            }
        }

        return false;
    }

    [AvaloniaFact]
    public void PopoverWindow_InteractiveControls_ExposeAccessibilityNames()
    {
        using var view = new AvaloniaPopoverView(
            new VoltTrayResourceCoordinator(),
            new FakeTransparencyProvider(true),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        view.Show(CreateTelemetry(), UITheme.Dark, DefaultIconRect, TaskbarEdge.Bottom, DefaultWorkArea);
        Dispatcher.UIThread.RunJobs();

        PopoverWindow window = view.CurrentWindow!;
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.StatusChip)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.Tab5DaysButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.TabMonthButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.TabOutagesButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.SelfTestButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.ToggleBeeperButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.ResumeMonitoringButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.ThemeToggleBtn)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.RetryUsbScanButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.OpenSettingsButton)));
    }
}
