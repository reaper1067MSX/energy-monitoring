using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Atoms;
using VoltTray.UI.Models;
using VoltTray.UI.TaskbarPill;
using VoltTray.UI.Tray;

namespace VoltTray.Tests;

[Collection("LiveDesktop")]
[Trait("Category", "Win32Integration")]
public partial class Win32UiIntegrationTests
{
    [LibraryImport("user32.dll")]
    private static partial uint GetGuiResources(IntPtr hProcess, uint uiFlags);

    [Fact]
    public void NativeWin32Surfaces_UpdateRecoverAndDispose_WithoutPerFrameGdiHandleLeaks()
    {
        IntPtr processHandle = Process.GetCurrentProcess().Handle;
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault();
        var anchor = new ViewRect(1700, 1032, 1732, 1064);
        var workArea = new ViewRect(0, 0, 1920, 1040);

        using var tray = new TrayRenderer(isLightTaskbarProvider: () => false);
        using var pillWindow = new TaskbarPillWindow(
            new TaskbarPillPlacementCalculator(),
            new TaskbarPillSurfaceRenderer(TrayIconRasterizer.CreateDefault()),
            new Win32FullscreenStateProvider(),
            isLightTaskbarProvider: () => false,
            enableNativeWindow: true);
        var tooltipProvider = new Win32TrackingTooltipProvider();
        using var pill = new TooltipTaskbarPillDecorator(pillWindow, tooltipProvider);

        // Warm up one-time Win32/DWM/Shell initialization and bounded surface pools before measuring per-frame delta.
        RunFrameTick(tray, pill, pillWindow, telemetry);
        for (int w = 0; w < 20; w++)
        {
            tray.UpdateIcon(telemetry.State, telemetry.BatteryPercentage, dpi: 96);
            tray.SetTooltip("VoltTray Smoke");
            pill.Update(telemetry);
            pillWindow.HandleWindowMessage(0x0400 + 102, IntPtr.Zero, IntPtr.Zero);
            pillWindow.HandleWindowMessage(0x02E0, (IntPtr)144, IntPtr.Zero);
        }

        // Allow asynchronous DWM/Shell surface initialization to settle before steady-state measurement.
        Thread.Sleep(200);
        Assert.True(tooltipProvider.IsRegistered, "Win32 tooltip tool registration (TTM_ADDTOOLW) failed.");

        pillWindow.HandleWindowMessage(0x0200, IntPtr.Zero, IntPtr.Zero);
        Assert.True(tooltipProvider.IsVisible, "Tracking tooltip should become visible on WM_MOUSEMOVE.");
        pillWindow.HandleWindowMessage(0x02A3, IntPtr.Zero, IntPtr.Zero);
        Assert.False(tooltipProvider.IsVisible, "Tracking tooltip should hide on WM_MOUSELEAVE.");

        uint gdiBeforePolling = GetGuiResources(processHandle, 0);
        for (int i = 0; i < 20; i++)
        {
            tray.UpdateIcon(telemetry.State, telemetry.BatteryPercentage, dpi: 96);
            tray.SetTooltip("VoltTray Smoke");
            pill.Update(telemetry);
            pillWindow.HandleWindowMessage(0x0400 + 102, IntPtr.Zero, IntPtr.Zero);
            pillWindow.HandleWindowMessage(0x02E0, (IntPtr)144, IntPtr.Zero);
        }
        uint gdiAfterPolling = GetGuiResources(processHandle, 0);

        Assert.True(
            gdiAfterPolling <= gdiBeforePolling + 2,
            $"Per-frame polling GDI leak detected across 20 ticks: before={gdiBeforePolling}, after={gdiAfterPolling}");
    }

    [Fact]
    public void TrayRenderer_OneThousandConsecutiveUpdates_MaintainsFlatGdiHandleCount()
    {
        IntPtr processHandle = Process.GetCurrentProcess().Handle;
        using var rasterizer = new TrayIconRasterizer();
        var iconFactory = new Win32NativeIconFactory();
        using var tray = new TrayRenderer(rasterizer, iconFactory, isLightTaskbarProvider: () => false, showTrayIcon: true);

        UpsOperationalState[] states = Enum.GetValues<UpsOperationalState>();
        int[] dpis = [96, 120, 144, 192];

        for (int i = 0; i < 5; i++)
        {
            tray.UpdateIcon(states[i % states.Length], 100, dpis[i % dpis.Length]);
            tray.SetTooltip("VoltTray Warmup");
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();

        uint gdiBefore = GetGuiResources(processHandle, 0);
        for (int i = 0; i < 1000; i++)
        {
            UpsOperationalState state = states[i % states.Length];
            int batteryPct = i % 101;
            int dpi = dpis[i % dpis.Length];
            tray.UpdateIcon(state, batteryPct, dpi);
            Assert.NotEqual(IntPtr.Zero, tray.CurrentHIcon);
        }

        uint gdiAfter = GetGuiResources(processHandle, 0);
        Assert.True(
            gdiAfter <= gdiBefore + 2,
            $"GDI handle leak detected across 1,000 consecutive TrayRenderer updates: before={gdiBefore}, after={gdiAfter}");
    }

    [Fact]
    public void TrayRenderer_ShowBalloon_HiddenAndVisibleIconModes_MaintainFlatGdiHandlesAndCleanUp()
    {
        IntPtr processHandle = Process.GetCurrentProcess().Handle;
        using var rasterizer = new TrayIconRasterizer();
        var iconFactory = new Win32NativeIconFactory();
        using var tray = new TrayRenderer(rasterizer, iconFactory, isLightTaskbarProvider: () => false, showTrayIcon: false);

        tray.UpdateIcon(UpsOperationalState.OnBattery, 50, dpi: 96);
        tray.ShowBalloon("Warmup", "Temporary hidden-icon balloon", NotificationSeverity.Warning);

        GC.Collect();
        GC.WaitForPendingFinalizers();

        uint gdiBefore = GetGuiResources(processHandle, 0);

        for (int i = 0; i < 10; i++)
        {
            tray.ShowBalloon($"Outage #{i}", "Operating on battery", NotificationSeverity.Warning);
        }

        tray.SetTrayIconVisibility(true);
        for (int i = 0; i < 10; i++)
        {
            tray.ShowBalloon($"Critical #{i}", "Battery critically low", NotificationSeverity.Critical);
        }

        tray.SetTrayIconVisibility(false);
        tray.ShowBalloon("Final", "Temporary balloon before dispose", NotificationSeverity.Info);

        uint gdiAfter = GetGuiResources(processHandle, 0);
        Assert.True(
            gdiAfter <= gdiBefore + 2,
            $"GDI handle leak detected during TrayRenderer.ShowBalloon: before={gdiBefore}, after={gdiAfter}");
    }

    [Fact]
    public void TaskbarPillWindow_OneThousandConsecutiveUpdates_MaintainsFlatGdiHandleCount()
    {
        IntPtr processHandle = Process.GetCurrentProcess().Handle;
        using var pillWindow = new TaskbarPillWindow(
            new TaskbarPillPlacementCalculator(),
            new TaskbarPillSurfaceRenderer(TrayIconRasterizer.CreateDefault()),
            new Win32FullscreenStateProvider(),
            isLightTaskbarProvider: () => false,
            enableNativeWindow: true);

        UpsOperationalState[] states = Enum.GetValues<UpsOperationalState>();
        int[] dpis = [96, 120, 144, 192];

        for (int i = 0; i < 5; i++)
        {
            UpsTelemetry warmup = UpsTelemetry.CreateDefault() with
            {
                State = states[i % states.Length],
                BatteryPercentage = 100
            };
            pillWindow.Update(warmup);
            pillWindow.HandleWindowMessage(0x0400 + 102, IntPtr.Zero, IntPtr.Zero);
            pillWindow.HandleWindowMessage(0x02E0, (IntPtr)dpis[i % dpis.Length], IntPtr.Zero);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();

        uint gdiBefore = GetGuiResources(processHandle, 0);
        for (int i = 0; i < 1000; i++)
        {
            UpsTelemetry sample = UpsTelemetry.CreateDefault() with
            {
                State = states[i % states.Length],
                BatteryPercentage = i % 101
            };
            int dpi = dpis[i % dpis.Length];
            pillWindow.Update(sample);
            pillWindow.HandleWindowMessage(0x0400 + 102, IntPtr.Zero, IntPtr.Zero);
            pillWindow.HandleWindowMessage(0x02E0, (IntPtr)dpi, IntPtr.Zero);
        }

        uint gdiAfter = GetGuiResources(processHandle, 0);
        Assert.True(
            gdiAfter <= gdiBefore + 2,
            $"GDI handle leak detected across 1,000 consecutive TaskbarPillWindow updates: before={gdiBefore}, after={gdiAfter}");
    }

    private static void RunFrameTick(
        TrayRenderer tray,
        ITaskbarPillView pill,
        TaskbarPillWindow pillWindow,
        UpsTelemetry telemetry)
    {
        tray.UpdateIcon(telemetry.State, telemetry.BatteryPercentage, dpi: 96);
        tray.SetTooltip("VoltTray Smoke");

        pill.Update(telemetry);
        pillWindow.HandleWindowMessage(0x0400 + 102, IntPtr.Zero, IntPtr.Zero);
        pillWindow.HandleWindowMessage(0x02E0, (IntPtr)144, IntPtr.Zero);
    }
}
