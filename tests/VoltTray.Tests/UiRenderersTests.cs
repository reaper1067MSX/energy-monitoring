using VoltTray.UI.Tray;
using VoltTray.UI.Popover;
using System.Globalization;
using System.Runtime.CompilerServices;
using SkiaSharp;
using VoltTray.Core.Battery;
using VoltTray.Core.History;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Atoms;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Hosting;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;

namespace VoltTray.Tests;

public class UiRenderersTests
{
    [Fact]
    public void TrayRenderer_UpdatesAllOperationalStates_WithoutLeak()
    {
        using var renderer = new TrayRenderer();

        renderer.UpdateIcon(UpsOperationalState.LineNormal, 100, dpi: 96);
        Assert.NotEqual(IntPtr.Zero, renderer.CurrentHIcon);

        renderer.UpdateIcon(UpsOperationalState.OnBattery, 73, dpi: 120);
        Assert.NotEqual(IntPtr.Zero, renderer.CurrentHIcon);

        renderer.UpdateIcon(UpsOperationalState.BatteryLow, 15, dpi: 144);
        Assert.NotEqual(IntPtr.Zero, renderer.CurrentHIcon);

        renderer.UpdateIcon(UpsOperationalState.ChargingAvr, 90, dpi: 96);
        Assert.NotEqual(IntPtr.Zero, renderer.CurrentHIcon);

        renderer.UpdateIcon(UpsOperationalState.Fault, 0, dpi: 96);
        Assert.NotEqual(IntPtr.Zero, renderer.CurrentHIcon);

        renderer.SetTooltip("VoltTray: En línea (100%)");
        Assert.Equal("VoltTray: En línea (100%)", renderer.CurrentTooltip);
    }

    [Fact]
    public void PopoverPainter_Placement_EnforcesExact372PxAndClampsToWorkArea()
    {
        var iconRect = new ViewRect(1800, 1040, 1824, 1064);
        var workArea = new ViewRect(0, 0, 1920, 1040);

        var bounds = PopoverPainter.CalculatePlacement(iconRect, TaskbarEdge.Bottom, workArea, cardHeight: 320);

        Assert.Equal(DesignTokens.Sizes.PopoverWidth, bounds.Width);
        Assert.Equal(372, bounds.Width);
        Assert.Equal(320, bounds.Height);
        Assert.True(bounds.Right <= workArea.Right);
        Assert.True(bounds.Top < iconRect.Top);
    }

    [Fact]
    public void PopoverPainter_FiresSelfTestAndBeeperEvents()
    {
        var painter = new PopoverPainter();
        bool testFired = false;
        bool beeperFired = false;

        painter.OnSelfTestRequested += () => testFired = true;
        painter.OnToggleBeeperRequested += () => beeperFired = true;

        painter.TriggerSelfTest();
        painter.TriggerToggleBeeper();

        Assert.True(testFired);
        Assert.True(beeperFired);
    }

    [Fact]
    public void ExitDialog_Enforces44PxButtonHeightAndReturnsChoices()
    {
        Assert.True(ExitDialog.ActionButtonHeight >= 44);
        Assert.Equal(560, ExitDialog.DialogWidth);
        Assert.Equal(220, ExitDialog.DialogHeight);

        var dialog = new ExitDialog();
        dialog.MockDialogHandler = _ => ExitDialogResult.Pause;

        var result = dialog.Show(UITheme.Dark);
        Assert.Equal(ExitDialogResult.Pause, result);
    }

    [Theory]
    [InlineData(0, 0, 2560, 1440, 0, 48, 2560, 1440, TaskbarEdge.Top)]
    [InlineData(0, 0, 2560, 1440, 64, 0, 2560, 1440, TaskbarEdge.Left)]
    [InlineData(0, 0, 2560, 1440, 0, 0, 2496, 1440, TaskbarEdge.Right)]
    [InlineData(0, 0, 2560, 1440, 0, 0, 2560, 1392, TaskbarEdge.Bottom)]
    public void Win32ScreenPlacementProvider_InferTaskbarEdge_DetectsAllFourMonitorEdges(
        int monitorLeft,
        int monitorTop,
        int monitorRight,
        int monitorBottom,
        int workLeft,
        int workTop,
        int workRight,
        int workBottom,
        TaskbarEdge expectedEdge)
    {
        var monitorBounds = new ViewRect(monitorLeft, monitorTop, monitorRight, monitorBottom);
        var workArea = new ViewRect(workLeft, workTop, workRight, workBottom);

        TaskbarEdge edge = Win32ScreenPlacementProvider.InferTaskbarEdge(monitorBounds, workArea);
        Assert.Equal(expectedEdge, edge);
    }

    [Fact]
    public void PopoverViewModel_OmitsUnavailableMetrics_AndUsesDynamicModelTitle()
    {
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with
        {
            TemperatureCelsius = null,
            ActiveLoadWatts = null,
            FaultReferenceVoltageAc = null,
            BankSpec = new BatteryBankSpec(SeriesBatteryCount: 2, NominalVoltageDc: 24.0, RatedCapacityAh: 9.0, Label: "Forza NT-2401PRO")
        };

        PopoverViewModel vm = PopoverViewModel.FromTelemetry(telemetry, CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal("Forza NT-2401PRO", vm.Title);
        Assert.Equal("FN", vm.Emblem);
        Assert.Equal("Line-Int", vm.RegulationModeText);
        Assert.Equal("216 Wh", vm.BankEnergyWhText);
        Assert.NotNull(vm.CellsSummaryText);
        Assert.Null(vm.TemperatureText);
        Assert.Null(vm.ActiveLoadWattsText);
        Assert.Null(vm.FaultReferenceText);

        UpsTelemetry distinctFault = telemetry with
        {
            InputVoltageAc = 117.3,
            FaultReferenceVoltageAc = 98.5
        };
        PopoverViewModel faultVm = PopoverViewModel.FromTelemetry(distinctFault, CultureInfo.GetCultureInfo("es-ES"));
        Assert.Equal("98.5 V", faultVm.FaultReferenceText);

        UpsTelemetry matchingFault = telemetry with
        {
            InputVoltageAc = 116.2,
            FaultReferenceVoltageAc = 116.2
        };
        PopoverViewModel matchingFaultVm = PopoverViewModel.FromTelemetry(matchingFault, CultureInfo.GetCultureInfo("es-ES"));
        Assert.Equal("116.2 V", matchingFaultVm.FaultReferenceText);
    }

    [Fact]
    public void PopoverPainter_Debounce350Ms_PreventsImmediateReopenAfterHide_AndAllowsKeyboardActions()
    {
        var clock = new StrongBox<DateTimeOffset>(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        using var painter = new PopoverPainter(enableNativeWindow: false, clock: () => clock.Value);
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault();
        var anchor = new ViewRect(1800, 1040, 1824, 1064);
        var workArea = new ViewRect(0, 0, 1920, 1040);

        bool beeperFired = false;
        painter.OnToggleBeeperRequested += () => beeperFired = true;

        painter.Show(telemetry, UITheme.Dark, anchor, TaskbarEdge.Bottom, workArea);
        Assert.True(painter.IsVisible);

        painter.Hide();
        Assert.False(painter.IsVisible);

        clock.Value = clock.Value.AddMilliseconds(100);
        painter.Show(telemetry, UITheme.Dark, anchor, TaskbarEdge.Bottom, workArea);
        Assert.False(painter.IsVisible);

        clock.Value = clock.Value.AddMilliseconds(300);
        painter.Show(telemetry, UITheme.Dark, anchor, TaskbarEdge.Bottom, workArea);
        Assert.True(painter.IsVisible);

        Assert.True(painter.HandleKeyDown(LocalizationConstants.VkTab));
        Assert.True(painter.HandleKeyDown(LocalizationConstants.VkReturn));
        Assert.True(beeperFired);

        Assert.True(painter.HandleKeyDown(LocalizationConstants.VkEscape));
        Assert.False(painter.IsVisible);
    }

    [Theory]
    [InlineData(TaskbarEdge.Bottom)]
    [InlineData(TaskbarEdge.Top)]
    [InlineData(TaskbarEdge.Left)]
    [InlineData(TaskbarEdge.Right)]
    public void PopoverPainter_CalculatePlacement_HandlesAllFourTaskbarEdgesWithinWorkArea(TaskbarEdge edge)
    {
        var workArea = new ViewRect(0, 0, 1920, 1040);
        var iconRect = edge switch
        {
            TaskbarEdge.Top => new ViewRect(1800, 8, 1824, 32),
            TaskbarEdge.Left => new ViewRect(8, 900, 32, 924),
            TaskbarEdge.Right => new ViewRect(1880, 900, 1904, 924),
            _ => new ViewRect(1800, 1016, 1824, 1040)
        };

        ViewRect bounds = PopoverPainter.CalculatePlacement(iconRect, edge, workArea);

        Assert.Equal(DesignTokens.Sizes.PopoverWidth, bounds.Width);
        Assert.True(bounds.Left >= workArea.Left);
        Assert.True(bounds.Right <= workArea.Right);
        Assert.True(bounds.Top >= workArea.Top);
        Assert.True(bounds.Bottom <= workArea.Bottom);
    }

    [Fact]
    public void TrayIconRasterizer_Renders32BppArgbWithTransparentBackground_DistinctStateShapes_AndTaskbarThemeColors()
    {
        ITrayIconRasterizer rasterizer = TrayIconRasterizer.CreateDefault();

        Assert.Equal(16, rasterizer.ResolvePhysicalSize(96));
        Assert.Equal(20, rasterizer.ResolvePhysicalSize(120));
        Assert.Equal(24, rasterizer.ResolvePhysicalSize(144));
        Assert.Equal(32, rasterizer.ResolvePhysicalSize(192));

        uint[] darkOnline = rasterizer.RenderArgbPixels(UpsOperationalState.LineNormal, 100, 20, isLightTaskbar: false);
        uint[] lightOnline = rasterizer.RenderArgbPixels(UpsOperationalState.LineNormal, 100, 20, isLightTaskbar: true);
        uint[] onBattery = rasterizer.RenderArgbPixels(UpsOperationalState.OnBattery, 50, 20, isLightTaskbar: false);
        uint[] fault = rasterizer.RenderArgbPixels(UpsOperationalState.Fault, 0, 20, isLightTaskbar: false);
        uint[] paused = rasterizer.RenderArgbPixels(UpsOperationalState.Paused, 0, 20, isLightTaskbar: false);
        uint[] noComm = rasterizer.RenderArgbPixels(UpsOperationalState.CommunicationsLost, 0, 20, isLightTaskbar: false);

        Assert.Equal(0x00u, darkOnline[0] >> 24);
        Assert.Contains(darkOnline, px => (px >> 24) == 0xFF);
        Assert.NotEqual(darkOnline, lightOnline);
        Assert.NotEqual(darkOnline, onBattery);
        Assert.NotEqual(onBattery, fault);
        Assert.NotEqual(fault, paused);
        Assert.NotEqual(paused, noComm);
    }

    [Fact]
    public void TrayRenderer_HandlesTaskbarCreatedMessage_WithoutLeakingIconHandle()
    {
        using var renderer = new TrayRenderer(isLightTaskbarProvider: () => true);
        renderer.UpdateIcon(UpsOperationalState.LineNormal, 100, dpi: 192);
        IntPtr iconBefore = renderer.CurrentHIcon;
        Assert.NotEqual(IntPtr.Zero, iconBefore);

        if (renderer.TaskbarCreatedMessageId != 0)
        {
            Assert.True(renderer.HandleWindowMessage(renderer.TaskbarCreatedMessageId, IntPtr.Zero));
        }

        Assert.Equal(iconBefore, renderer.CurrentHIcon);
    }

    public static IEnumerable<object[]> AllSvgIconNamesData() =>
        SvgIconConstants.AllIconNames.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(AllSvgIconNamesData))]
    public void SkiaSvgIconLibrary_LoadsAndRasterizesAll26HandoffIcons_AsPremultipliedArgb(string iconName)
    {
        using ISvgIconLibrary library = new SkiaSvgIconLibrary();
        uint[]? pixels = library.RenderArgbPixels(iconName, 24, SKColors.White);

        Assert.NotNull(pixels);
        Assert.Equal(24 * 24, pixels.Length);
        Assert.Contains(pixels, px => (px >> 24) > 0);
        Assert.All(pixels, px =>
        {
            byte a = (byte)(px >> 24);
            byte r = (byte)((px >> 16) & 0xFF);
            byte g = (byte)((px >> 8) & 0xFF);
            byte b = (byte)(px & 0xFF);
            Assert.True(r <= a && g <= a && b <= a);
        });
    }

    [Fact]
    public void SkiaSvgIconLibrary_PreservesTwoToneDetail_ForTintedDialogWarning_AndTrayOnBatteryDigits()
    {
        using ISvgIconLibrary library = new SkiaSvgIconLibrary();

        uint[]? lightTintedWarning = library.RenderArgbPixels(SvgIconConstants.DialogWarning, 24, SKColor.Parse("#FFB84D"));
        uint[]? darkTintedWarning = library.RenderArgbPixels(SvgIconConstants.DialogWarning, 24, SKColor.Parse("#005FB8"));
        uint[]? onBattery = library.RenderArgbPixels(SvgIconConstants.TrayOnBattery, 24);

        Assert.NotNull(lightTintedWarning);
        Assert.NotNull(darkTintedWarning);
        Assert.NotNull(onBattery);

        Assert.True(CountDistinctOpaqueColors(lightTintedWarning) > 1);
        Assert.True(CountDistinctOpaqueColors(darkTintedWarning) > 1);
        Assert.True(CountDistinctOpaqueColors(onBattery) > 1);
    }

    [Fact]
    public void UiLocalizationCatalog_ResolvesEnglishAndSpanishFromLocalizationConstants()
    {
        CultureInfo english = CultureInfo.GetCultureInfo("en-US");
        CultureInfo spanish = CultureInfo.GetCultureInfo("es-ES");

        Assert.False(UiLocalizationCatalog.IsSpanish(english));
        Assert.True(UiLocalizationCatalog.IsSpanish(spanish));
        Assert.Equal(
            LocalizationConstants.ExitTitleEn,
            UiLocalizationCatalog.Resolve(LocalizationConstants.ExitTitleEn, LocalizationConstants.ExitTitleEs, english));
        Assert.Equal(
            LocalizationConstants.ExitTitleEs,
            UiLocalizationCatalog.Resolve(LocalizationConstants.ExitTitleEn, LocalizationConstants.ExitTitleEs, spanish));
    }

    private static int CountDistinctOpaqueColors(uint[] pixels) =>
        pixels.Where(px => (px >> 24) == 0xFF).Distinct().Count();

    [Fact]
    public void SkiaPopoverSurfaceRenderer_RendersDistinctLightAndDarkSplitCockpitCards_AndHandlesUnavailableMetrics()
    {
        using ISvgIconLibrary library = new SkiaSvgIconLibrary();
        using IPopoverSurfaceRenderer renderer = new SkiaPopoverSurfaceRenderer(library);

        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with
        {
            TemperatureCelsius = null,
            ActiveLoadWatts = null,
            FaultReferenceVoltageAc = null,
            EstimatedRuntimeMinutes = 25
        };
        PopoverViewModel vm = PopoverViewModel.FromTelemetry(telemetry, CultureInfo.GetCultureInfo("es-ES"));
        int width = DesignTokens.Sizes.PopoverWidth;
        int height = DesignTokens.Sizes.PopoverCardHeight;

        byte[] darkBytes = renderer.RenderBgra32(new PopoverRenderState(vm, UITheme.Dark, width, height, PopoverActionId.SelfTest));
        byte[] lightBytes = renderer.RenderBgra32(new PopoverRenderState(vm, UITheme.Light, width, height, PopoverActionId.ToggleBeeper));

        Assert.Equal(width * height * 4, darkBytes.Length);
        Assert.Equal(width * height * 4, lightBytes.Length);
        Assert.NotEqual(darkBytes, lightBytes);

        byte[] darkPng = renderer.RenderPng(new PopoverRenderState(vm, UITheme.Dark, width, height));
        Assert.True(darkPng.Length > 1000);
    }

    [Fact]
    public void PopoverPainter_PointerHitTesting_TriggersButtonEventsWithin44PxTargetsOnly()
    {
        using var painter = new PopoverPainter(enableNativeWindow: false);
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault();
        var anchor = new ViewRect(1800, 1040, 1824, 1064);
        var workArea = new ViewRect(0, 0, 1920, 1040);

        int selfTestCount = 0;
        int beeperCount = 0;
        painter.OnSelfTestRequested += () => selfTestCount++;
        painter.OnToggleBeeperRequested += () => beeperCount++;

        painter.Show(telemetry, UITheme.Light, anchor, TaskbarEdge.Bottom, workArea);
        var layout = new PopoverHitTestLayout(DesignTokens.Sizes.PopoverWidth, DesignTokens.Sizes.PopoverCardHeight);

        Assert.True(painter.HandlePointerDown(layout.SelfTestButton.Left + 10, layout.SelfTestButton.Top + 10));
        Assert.True(painter.HandlePointerUp(layout.SelfTestButton.Left + 10, layout.SelfTestButton.Top + 10));

        Assert.True(painter.HandlePointerDown(layout.ToggleBeeperButton.Left + 10, layout.ToggleBeeperButton.Top + 10));
        Assert.True(painter.HandlePointerUp(layout.ToggleBeeperButton.Left + 10, layout.ToggleBeeperButton.Top + 10));

        Assert.False(painter.HandlePointerDown(20, 20));
        Assert.False(painter.HandlePointerUp(20, 20));

        Assert.Equal(1, selfTestCount);
        Assert.Equal(1, beeperCount);
    }

    [Fact]
    public void Win32ContextMenu_ReturnsMockedAction_AndReturnsNoneWhenNativeMenuDisabled()
    {
        var menu = new Win32ContextMenu(enableNativeMenu: false);
        var state = new ContextMenuState(IsPaused: false, IsBeeperMuted: true, IsTestInProgress: false);

        Assert.Equal(ContextMenuAction.None, menu.Show(state));

        menu.MockMenuHandler = s => s.IsBeeperMuted ? ContextMenuAction.ToggleBeeper : ContextMenuAction.Open;
        Assert.Equal(ContextMenuAction.ToggleBeeper, menu.Show(state));
    }

    [Fact]
    public void FluentBatterySvgBuilder_GeneratesStyleAViewBox_ProportionalBar_AndDistinctStateBadges()
    {
        string fullOnline = FluentBatterySvgBuilder.BuildIconSvg(UpsOperationalState.LineNormal, 100, isLightTaskbar: false);
        string halfBattery = FluentBatterySvgBuilder.BuildIconSvg(UpsOperationalState.OnBattery, 50, isLightTaskbar: true);
        string zeroBattery = FluentBatterySvgBuilder.BuildIconSvg(UpsOperationalState.BatteryLow, 0, isLightTaskbar: true);
        string noComm = FluentBatterySvgBuilder.BuildIconSvg(UpsOperationalState.CommunicationsLost, 100, isLightTaskbar: false);

        Assert.Contains("viewBox=\"0 0 28 16\"", fullOnline, StringComparison.Ordinal);
        Assert.Contains("width=\"17.6\"", fullOnline, StringComparison.Ordinal);
        Assert.Contains("url(#bf)", fullOnline, StringComparison.Ordinal);
        Assert.Contains("M13.4 1.2L8.9 8.2H12.4L11.4 14L16.1 6.8H12.6L13.4 1.2Z", fullOnline, StringComparison.Ordinal);

        Assert.Contains("width=\"8.8\"", halfBattery, StringComparison.Ordinal);
        Assert.Contains("#f59e0b", halfBattery, StringComparison.Ordinal);

        Assert.DoesNotContain("rx=\"1.2\"", zeroBattery, StringComparison.Ordinal);
        Assert.DoesNotContain("rx=\"1.2\"", noComm, StringComparison.Ordinal);
        Assert.Contains("M10.2 5.7L14.8 10.3", noComm, StringComparison.Ordinal);
    }

    [Fact]
    public void RingBatterySvgBuilder_GeneratesStyleDRing_WithProportionalOffset_AndStateGlyphs()
    {
        string fullOnline = RingBatterySvgBuilder.BuildIconSvg(UpsOperationalState.LineNormal, 100, isLightTaskbar: true);
        string halfBattery = RingBatterySvgBuilder.BuildIconSvg(UpsOperationalState.OnBattery, 50, isLightTaskbar: false);
        string noComm = RingBatterySvgBuilder.BuildIconSvg(UpsOperationalState.CommunicationsLost, 100, isLightTaskbar: false);

        Assert.Contains("viewBox=\"0 0 24 24\"", fullOnline, StringComparison.Ordinal);
        Assert.Contains("stroke-dasharray=\"57.81\"", fullOnline, StringComparison.Ordinal);
        Assert.Contains("stroke-dashoffset=\"0\"", fullOnline, StringComparison.Ordinal);
        Assert.Contains("M12.8 6.8L8.8 12.6H11.8L11.2 17.2L15.2 11.4H12.2L12.8 6.8Z", fullOnline, StringComparison.Ordinal);

        Assert.Contains("stroke-dashoffset=\"28.91\"", halfBattery, StringComparison.Ordinal);
        Assert.Contains("#fbbf24", halfBattery, StringComparison.Ordinal);

        Assert.DoesNotContain("stroke-dasharray=\"57.81\"", noComm, StringComparison.Ordinal);
        Assert.Contains("M9 9L15 15M15 9L9 15", noComm, StringComparison.Ordinal);
    }

    [Fact]
    public void PopoverLayoutA_ComputesSemanticKpis_SwitchesHistoryTabsOnClick_AndRendersAllTabs()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var history = new TelemetryHistorySnapshot(
            TodayEnergyKwh: 1.8,
            SessionPeakWatts: 412,
            TodayMinInputAc: 115.0,
            TodayMaxInputAc: 121.0,
            TodayAvrCount: 2,
            TodayOutageCount: 1,
            RecentDays:
            [
                new DailyTelemetrySummary(today.AddDays(-2), 3.4, 540, 112.0, 122.0, 2, 0, 0),
                new DailyTelemetrySummary(today, 1.8, 412, 115.0, 121.0, 2, 1, 180)
            ],
            RecentOutages:
            [
                new PowerOutageEvent(DateTimeOffset.Now.AddHours(-2), 180, 24.6, 2)
            ]);

        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with { LoadPercentage = 18, ActiveLoadWatts = 216 };
        PopoverViewModel vm = PopoverViewModel.FromTelemetry(telemetry, CultureInfo.InvariantCulture, history);

        Assert.Equal("984 W", vm.FreeWattsText);
        Assert.Equal("412 W", vm.SessionMaxWattsText);
        Assert.Equal("1.8 kWh", vm.TodayUsageText);
        Assert.Equal("45 Wh", PopoverViewModel.FormatEnergyText(0.045));
        Assert.Equal("0 Wh", PopoverViewModel.FormatEnergyText(0.0));
        Assert.Equal("115–121V", vm.AcRangeText);
        Assert.Equal("2 AVR · 1 Out", vm.GridEventsText);
        Assert.Equal(MetricSeverity.Medium, vm.GridEventsSeverity);
        Assert.Equal("Float", vm.ChargeStageText);

        using var painter = new PopoverPainter(enableNativeWindow: false);
        painter.Show(telemetry, UITheme.Dark, new ViewRect(1800, 1040, 1824, 1064), TaskbarEdge.Bottom, new ViewRect(0, 0, 1920, 1040), history);
        var layout = new PopoverHitTestLayout(DesignTokens.Sizes.PopoverWidth, DesignTokens.Sizes.PopoverCardHeight);

        Assert.Equal(HistoryViewTab.FiveDays, painter.ActiveHistoryTab);

        Assert.True(painter.HandlePointerDown(layout.HistoryTabMonth.Left + 5, layout.HistoryTabMonth.Top + 5));
        Assert.True(painter.HandlePointerUp(layout.HistoryTabMonth.Left + 5, layout.HistoryTabMonth.Top + 5));
        Assert.Equal(HistoryViewTab.Month, painter.ActiveHistoryTab);

        Assert.True(painter.HandlePointerDown(layout.HistoryTabOutages.Left + 5, layout.HistoryTabOutages.Top + 5));
        Assert.True(painter.HandlePointerUp(layout.HistoryTabOutages.Left + 5, layout.HistoryTabOutages.Top + 5));
        Assert.Equal(HistoryViewTab.OutageDays, painter.ActiveHistoryTab);

        using var svgLib = new SkiaSvgIconLibrary();
        using var renderer = new SkiaPopoverSurfaceRenderer(svgLib);
        foreach (HistoryViewTab tab in Enum.GetValues<HistoryViewTab>())
        {
            byte[] png = renderer.RenderPng(new PopoverRenderState(
                vm,
                UITheme.Dark,
                DesignTokens.Sizes.PopoverWidth,
                DesignTokens.Sizes.PopoverCardHeight,
                UseAcrylicBackdrop: true,
                ActiveHistoryTab: tab));
            Assert.True(png.Length > 1000);
        }

        Assert.Equal(708, DesignTokens.Sizes.PopoverCardHeight);

        byte[] fiveDaysBgra = renderer.RenderBgra32(new PopoverRenderState(
            vm,
            UITheme.Dark,
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            UseAcrylicBackdrop: true,
            ActiveHistoryTab: HistoryViewTab.FiveDays));
        int stride = DesignTokens.Sizes.PopoverWidth * 4;
        var upperColors = new HashSet<uint>();
        for (int y = 20; y < 260; y += 4)
        {
            for (int x = 20; x < DesignTokens.Sizes.PopoverWidth - 20; x += 4)
            {
                int offset = (y * stride) + (x * 4);
                upperColors.Add(BitConverter.ToUInt32(fiveDaysBgra, offset));
            }
        }
        Assert.True(upperColors.Count > 25, $"Expected rich upper popover content (header/cards) with 5 Days active, found only {upperColors.Count} distinct colors.");

        TelemetryHistorySnapshot multiOutageHistory = history with
        {
            RecentOutages =
            [
                new PowerOutageEvent(DateTimeOffset.UtcNow.AddDays(-1), 240, 25.10, 2),
                new PowerOutageEvent(DateTimeOffset.UtcNow.AddDays(-5), 840, 23.40, 0),
                new PowerOutageEvent(DateTimeOffset.UtcNow.AddDays(-12), 120, 25.80, 0)
            ]
        };
        PopoverViewModel multiOutageVm = PopoverViewModel.FromTelemetry(telemetry, CultureInfo.InvariantCulture, multiOutageHistory);
        byte[] outagesPng = renderer.RenderPng(new PopoverRenderState(
            multiOutageVm,
            UITheme.Dark,
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            UseAcrylicBackdrop: true,
            ActiveHistoryTab: HistoryViewTab.OutageDays));
        Assert.True(outagesPng.Length > 1000);

        byte[] emptyOutagesPng = renderer.RenderPng(new PopoverRenderState(
            PopoverViewModel.FromTelemetry(telemetry, CultureInfo.InvariantCulture, history: null),
            UITheme.Light,
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            UseAcrylicBackdrop: false,
            ActiveHistoryTab: HistoryViewTab.OutageDays));
        Assert.True(emptyOutagesPng.Length > 1000);
    }

    [Fact]
    public void MonthCalendar_RendersNominalMediumCriticalOffAndOutageColors_WithCleanSpacing()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        int daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        var days = new List<DailyTelemetrySummary>(daysInMonth);

        for (int day = 1; day <= daysInMonth; day++)
        {
            DateOnly date = firstOfMonth.AddDays(day - 1);
            if (day % 7 == 6 || day % 7 == 0)
            {
                continue; // PC off day
            }

            double kwh = day == 17 ? 5.2 : (day % 5 == 4 ? 3.4 : 2.1);
            int outages = day is 11 or 19 or 24 ? 1 : 0;
            days.Add(new DailyTelemetrySummary(date, kwh, 400, 115.0, 121.0, day % 3, outages, outages * 180));
        }

        var snapshot = new TelemetryHistorySnapshot(
            TodayEnergyKwh: 2.1,
            SessionPeakWatts: 400,
            TodayMinInputAc: 115.0,
            TodayMaxInputAc: 121.0,
            TodayAvrCount: 1,
            TodayOutageCount: 0,
            RecentDays: days,
            RecentOutages: []);

        UpsTelemetry telemetry = UpsTelemetry.CreateDefault();
        PopoverViewModel vm = PopoverViewModel.FromTelemetry(telemetry, CultureInfo.InvariantCulture, snapshot);
        using var svgLib = new SkiaSvgIconLibrary();
        using var renderer = new SkiaPopoverSurfaceRenderer(svgLib);

        byte[] bgra = renderer.RenderBgra32(new PopoverRenderState(
            vm,
            UITheme.Dark,
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            UseAcrylicBackdrop: true,
            ActiveHistoryTab: HistoryViewTab.Month));

        bool hasGreen = false;
        bool hasAmber = false;
        bool hasRed = false;
        int stride = DesignTokens.Sizes.PopoverWidth * 4;
        for (int y = 430; y < 600; y++)
        {
            for (int x = 24; x < DesignTokens.Sizes.PopoverWidth - 24; x++)
            {
                int offset = (y * stride) + (x * 4);
                byte b = bgra[offset];
                byte g = bgra[offset + 1];
                byte r = bgra[offset + 2];

                if (g > r + 40 && g > b + 15)
                {
                    hasGreen = true;
                }
                else if (r > b + 60 && g > b + 35 && r >= g)
                {
                    hasAmber = true;
                }
                else if (r > g + 45 && r > b + 20)
                {
                    hasRed = true;
                }
            }
        }

        Assert.True(hasGreen, "Expected Nominal green tiles in Month calendar.");
        Assert.True(hasAmber, "Expected Medium amber tiles in Month calendar.");
        Assert.True(hasRed, "Expected Critical/Outage red tiles/dots in Month calendar.");
    }

    [Fact]
    public void PopoverTooltipLayout_ResolvesKpiBarAndCalendarDayTooltips_AndRendersOverlay()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        var history = new TelemetryHistorySnapshot(
            TodayEnergyKwh: 1.8,
            SessionPeakWatts: 412,
            TodayMinInputAc: 115.0,
            TodayMaxInputAc: 121.0,
            TodayAvrCount: 2,
            TodayOutageCount: 1,
            RecentDays:
            [
                new DailyTelemetrySummary(today.AddDays(-1), 2.4, 380, 116.0, 120.0, 1, 0, 0),
                new DailyTelemetrySummary(today, 1.8, 412, 115.0, 121.0, 2, 1, 180)
            ],
            RecentOutages: []);

        IReadOnlyList<PopoverTooltipHitZone> fiveDayZones = PopoverTooltipLayout.BuildZones(
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            HistoryViewTab.FiveDays,
            history,
            today);

        PopoverTooltipHitZone? acRangeZone = PopoverTooltipLayout.FindTooltip(fiveDayZones, 40, 222);
        Assert.NotNull(acRangeZone);
        Assert.Equal(LocalizationConstants.TipAcRange, acRangeZone.Value.Text);

        PopoverTooltipHitZone? freeZone = PopoverTooltipLayout.FindTooltip(fiveDayZones, 45, 340);
        Assert.NotNull(freeZone);
        Assert.Equal(LocalizationConstants.TipFree, freeZone.Value.Text);

        PopoverTooltipHitZone todayBarZone = fiveDayZones.LastOrDefault(z => z.Text.StartsWith("Today:", StringComparison.Ordinal));
        Assert.False(string.IsNullOrEmpty(todayBarZone.Text));
        Assert.Contains("1.8 kWh", todayBarZone.Text, StringComparison.Ordinal);
        Assert.Contains("Peak 412 W", todayBarZone.Text, StringComparison.Ordinal);

        IReadOnlyList<PopoverTooltipHitZone> monthZones = PopoverTooltipLayout.BuildZones(
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            HistoryViewTab.Month,
            history,
            today);
        PopoverTooltipHitZone todayCellZone = monthZones.FirstOrDefault(z => z.Text.StartsWith($"Day {today.Day}:", StringComparison.Ordinal));
        Assert.False(string.IsNullOrEmpty(todayCellZone.Text));
        Assert.Contains("1 outage(s)", todayCellZone.Text, StringComparison.Ordinal);

        using var svgLib = new SkiaSvgIconLibrary();
        using var renderer = new SkiaPopoverSurfaceRenderer(svgLib);
        PopoverViewModel vm = PopoverViewModel.FromTelemetry(UpsTelemetry.CreateDefault(), CultureInfo.InvariantCulture, history);
        byte[] withTip = renderer.RenderBgra32(new PopoverRenderState(
            vm,
            UITheme.Dark,
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            UseAcrylicBackdrop: true,
            ActiveHistoryTab: HistoryViewTab.FiveDays,
            ActiveTooltip: todayBarZone));
        byte[] withoutTip = renderer.RenderBgra32(new PopoverRenderState(
            vm,
            UITheme.Dark,
            DesignTokens.Sizes.PopoverWidth,
            DesignTokens.Sizes.PopoverCardHeight,
            UseAcrylicBackdrop: true,
            ActiveHistoryTab: HistoryViewTab.FiveDays,
            ActiveTooltip: null));

        Assert.NotEqual(withoutTip, withTip);
    }

    [Fact]
    public void TrayRenderer_HandleWindowMessage_RaisesSystemThemeOrPowerChanged_OnThemeAndPowerBroadcastOnly()
    {
        using var renderer = new TrayRenderer();
        int raisedCount = 0;
        renderer.OnSystemThemeOrPowerChanged += () => raisedCount++;

        const uint wmSettingChange = 0x001Au;
        const uint wmThemeChanged = 0x031Au;
        const uint wmPowerBroadcast = 0x0218u;
        const nint pbtApmPowerStatusChange = 0x000A;
        const nint pbtApmSuspend = 0x0004;

        Assert.False(renderer.HandleWindowMessage(wmSettingChange, IntPtr.Zero, IntPtr.Zero));
        Assert.False(renderer.HandleWindowMessage(wmThemeChanged, IntPtr.Zero, IntPtr.Zero));
        Assert.False(renderer.HandleWindowMessage(wmPowerBroadcast, pbtApmPowerStatusChange, IntPtr.Zero));
        Assert.False(renderer.HandleWindowMessage(wmPowerBroadcast, pbtApmSuspend, IntPtr.Zero));

        Assert.Equal(3, raisedCount);
    }

    [Fact]
    public void Win32TransparencyStatusProvider_ReturnsFalse_WhenHighContrastEnabled()
    {
        var provider = new Win32TransparencyStatusProvider(highContrastProvider: () => true);

        Assert.True(provider.IsHighContrastEnabled());
        Assert.False(provider.IsTransparencyEnabled());
    }

    [Fact]
    public void UiLocalizationCatalog_ResolvePreferredCulture_UsesNativeProviderOrFallsBack()
    {
        CultureInfo spanish = UiLocalizationCatalog.ResolvePreferredCulture(() => CultureInfo.GetCultureInfo("es-EC"));
        CultureInfo fallback = UiLocalizationCatalog.ResolvePreferredCulture(() => null);

        Assert.Equal("es-EC", spanish.Name);
        Assert.True(UiLocalizationCatalog.IsSpanish(spanish));
        Assert.Equal(CultureInfo.CurrentUICulture, fallback);
    }

    [Fact]
    public void TrayRenderer_ShowBalloon_WithoutIconOrAfterDispose_DegradesSafelyWithoutThrowing()
    {
        var renderer = new TrayRenderer(showTrayIcon: false);

        // No icon rendered yet (_currentHIcon == IntPtr.Zero)
        renderer.ShowBalloon("Power outage", "On battery", NotificationSeverity.Warning);

        // Oversized strings with surrogate pair near truncation boundary in hidden-icon mode after icon exists
        renderer.UpdateIcon(UpsOperationalState.OnBattery, 40, dpi: 96);
        string longTitle = new string('A', 62) + "🔋";
        string longMessage = new string('B', 254) + "🔋";
        renderer.ShowBalloon(longTitle, longMessage, NotificationSeverity.Critical);

        // Transitioning back to visible tray icon cleans up temporary balloon state safely
        renderer.SetTrayIconVisibility(true);
        renderer.ShowBalloon("Power restored", "Back online", NotificationSeverity.Info);

        renderer.Dispose();
        Assert.Equal(IntPtr.Zero, renderer.WindowHandle);
        Assert.Equal(IntPtr.Zero, renderer.CurrentHIcon);

        // Post-dispose call must remain a safe no-op
        renderer.ShowBalloon("Post-dispose", "Ignored safely", NotificationSeverity.Info);
    }
}
