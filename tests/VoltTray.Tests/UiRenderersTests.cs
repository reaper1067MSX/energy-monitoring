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
    public void PopoverLayoutA_ComputesSemanticKpis()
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

    [Fact]
    public void TrayVisualStateResolver_AndTrayIconRasterizer_MapAndRenderAll8StatesAcrossThemes()
    {
        Assert.Equal(TrayVisualState.Online, TrayVisualStateResolver.Resolve(UpsOperationalState.LineNormal, 100));
        Assert.Equal(TrayVisualState.Charging, TrayVisualStateResolver.Resolve(UpsOperationalState.LineNormal, 72));
        Assert.Equal(TrayVisualState.AvrActive, TrayVisualStateResolver.Resolve(UpsOperationalState.ChargingAvr, 100));
        Assert.Equal(TrayVisualState.AvrActive, TrayVisualStateResolver.Resolve(UpsOperationalState.LineNormal, 100, isAvrActive: true));
        Assert.Equal(TrayVisualState.OnBattery, TrayVisualStateResolver.Resolve(UpsOperationalState.OnBattery, 50));
        Assert.Equal(TrayVisualState.CriticalLow, TrayVisualStateResolver.Resolve(UpsOperationalState.OnBattery, 20));
        Assert.Equal(TrayVisualState.CriticalLow, TrayVisualStateResolver.Resolve(UpsOperationalState.BatteryLow, 50));
        Assert.Equal(TrayVisualState.UpsFault, TrayVisualStateResolver.Resolve(UpsOperationalState.Fault, 100));
        Assert.Equal(TrayVisualState.LostConnection, TrayVisualStateResolver.Resolve(UpsOperationalState.CommunicationsLost, 0));
        Assert.Equal(TrayVisualState.Paused, TrayVisualStateResolver.Resolve(UpsOperationalState.Paused, 100));

        using var rasterizer = TrayIconRasterizer.CreateDefault();
        uint[] darkOnline = rasterizer.RenderArgbPixels(UpsOperationalState.LineNormal, 100, 32, isLightTaskbar: false);
        uint[] darkCharging = rasterizer.RenderArgbPixels(UpsOperationalState.LineNormal, 72, 32, isLightTaskbar: false);
        uint[] darkAvr = rasterizer.RenderArgbPixels(UpsOperationalState.ChargingAvr, 100, 32, isLightTaskbar: false);
        uint[] darkOnBat = rasterizer.RenderArgbPixels(UpsOperationalState.OnBattery, 50, 32, isLightTaskbar: false);
        uint[] darkCrit = rasterizer.RenderArgbPixels(UpsOperationalState.BatteryLow, 15, 32, isLightTaskbar: false);
        uint[] darkFault = rasterizer.RenderArgbPixels(UpsOperationalState.Fault, 0, 32, isLightTaskbar: false);
        uint[] darkLost = rasterizer.RenderArgbPixels(UpsOperationalState.CommunicationsLost, 0, 32, isLightTaskbar: false);
        uint[] darkPaused = rasterizer.RenderArgbPixels(UpsOperationalState.Paused, 100, 32, isLightTaskbar: false);
        uint[] lightOnline = rasterizer.RenderArgbPixels(UpsOperationalState.LineNormal, 100, 32, isLightTaskbar: true);

        Assert.NotEqual(darkOnline, darkCharging);
        Assert.NotEqual(darkOnline, darkAvr);
        Assert.NotEqual(darkAvr, darkOnBat);
        Assert.NotEqual(darkOnBat, darkCrit);
        Assert.NotEqual(darkCrit, darkFault);
        Assert.NotEqual(darkFault, darkLost);
        Assert.NotEqual(darkLost, darkPaused);
        Assert.NotEqual(darkOnline, lightOnline);
    }
}
