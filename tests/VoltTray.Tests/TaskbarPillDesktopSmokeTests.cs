using System.Diagnostics;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;
using VoltTray.UI.TaskbarPill;

namespace VoltTray.Tests;

[Trait("Category", "DesktopSmoke")]
public sealed class TaskbarPillDesktopSmokeTests
{
    [Fact]
    public void UiaTaskbarElementLocator_ResolvesLiveTaskbarGeometry_WithOrderingZeroOverlapAndCleanDispose()
    {
        if (!Environment.UserInteractive)
        {
            return;
        }

        TaskbarPillGeometrySnapshot? snapshot = null;
        using (var locator = new UiaTaskbarElementLocator())
        {
            locator.RequestRefresh();
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 2000)
            {
                snapshot = locator.GetLatestSnapshot();
                if (snapshot is { ClockButtonRect: not null, ControlCenterRect: not null })
                {
                    break;
                }

                Thread.Sleep(50);
            }
        }

        if (snapshot is not { ClockButtonRect: { } clockRect, ControlCenterRect: { } controlCenterRect })
        {
            // Headless / Session 0 or non-Windows-11 taskbar without Shell_TrayWnd SystemTrayFrame elements.
            return;
        }

        Assert.True(clockRect.Width > 0 && clockRect.Height > 0);
        Assert.True(controlCenterRect.Width > 0 && controlCenterRect.Height > 0);
        Assert.True(controlCenterRect.Right <= clockRect.Left);

        var calculator = new TaskbarPillPlacementCalculator();
        var layoutSnapshot = new TaskbarPillLayoutSnapshot(
            TaskbarRect: new ViewRect(0, clockRect.Top - 2, clockRect.Right + 20, clockRect.Bottom + 2),
            TrayNotifyRect: new ViewRect(controlCenterRect.Left - 200, clockRect.Top - 2, clockRect.Right + 20, clockRect.Bottom + 2),
            StartButtonRect: null,
            WidgetRect: null,
            AppListRect: null,
            TaskbarGeometry: snapshot,
            AnchorPillNextToClock: true);

        ViewRect pillRect = calculator.Calculate(layoutSnapshot);
        Assert.False(Overlaps(pillRect, clockRect));
        Assert.False(Overlaps(pillRect, controlCenterRect));
    }

    [Fact]
    public void Win32ShellSpacerBridge_LiveAttachOnWindows11_OpensClockSlotWithoutOverlapAndCleansUpOnDispose()
    {
        if (!Environment.UserInteractive)
        {
            return;
        }

        int requestedWidth = Win32UiConstants.PillDefaultWidthPx + (Win32UiConstants.PillEdgeGapPx * 2);
        TaskbarPillGeometrySnapshot? initialSnapshot = null;

        using (var initialLocator = new UiaTaskbarElementLocator())
        {
            var initSw = Stopwatch.StartNew();
            while (initSw.ElapsedMilliseconds < 2000)
            {
                initialLocator.RequestRefresh();
                initialSnapshot = initialLocator.GetLatestSnapshot();
                if (initialSnapshot is { ClockButtonRect: not null, ControlCenterRect: not null })
                {
                    break;
                }

                Thread.Sleep(50);
            }
        }

        if (initialSnapshot is not { ClockButtonRect: { } initClock, ControlCenterRect: { } initControl })
        {
            return;
        }

        var calculator = new TaskbarPillPlacementCalculator();
        if (initClock.Left - initControl.Right >= requestedWidth)
        {
            // Native empty slot is already wide enough (e.g., Windows 11 26H2); verify SlotMode directly.
            TaskbarPillGeometrySnapshot nativeSlotGeometry = initialSnapshot with { IsClockSpacerActive = true };
            var nativeLayout = new TaskbarPillLayoutSnapshot(
                TaskbarRect: new ViewRect(0, initClock.Top - 2, initClock.Right + 20, initClock.Bottom + 2),
                TrayNotifyRect: new ViewRect(initControl.Left - 200, initClock.Top - 2, initClock.Right + 20, initClock.Bottom + 2),
                StartButtonRect: null,
                WidgetRect: null,
                AppListRect: null,
                TaskbarGeometry: nativeSlotGeometry,
                AnchorPillNextToClock: true);

            ViewRect nativePillRect = calculator.Calculate(nativeLayout);
            Assert.True(initControl.Right <= nativePillRect.Left);
            Assert.True(nativePillRect.Right <= initClock.Left);
            Assert.False(Overlaps(nativePillRect, initClock));
            Assert.False(Overlaps(nativePillRect, initControl));
            return;
        }

        string bridgeDllPath = Path.Combine(AppContext.BaseDirectory, Win32UiConstants.ShellBridgeDllFileName);
        if (!File.Exists(bridgeDllPath))
        {
            return;
        }

        TaskbarPillGeometrySnapshot? activeSnapshot = null;
        using (var locator = new UiaTaskbarElementLocator())
        using (var bridge = new Win32ShellSpacerBridge(sourceDllPath: bridgeDllPath, versionTag: $"smoke-{Guid.NewGuid():N}"))
        {
            bridge.EnsureAttached(requestedWidth, Win32UiConstants.PillDefaultHeightPx);
            if (bridge.Status is ShellBridgeStatus.FallbackUnavailable or ShellBridgeStatus.FallbackConflict)
            {
                return;
            }

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 2500)
            {
                locator.RequestRefresh();
                TaskbarPillGeometrySnapshot? candidate = locator.GetLatestSnapshot();
                if (bridge.Status == ShellBridgeStatus.Active &&
                    candidate is { ClockButtonRect: { } cRect, ControlCenterRect: { } ccRect } &&
                    (cRect.Left - ccRect.Right) >= requestedWidth)
                {
                    activeSnapshot = candidate with { IsClockSpacerActive = true };
                    break;
                }

                Thread.Sleep(75);
            }

            Assert.NotNull(activeSnapshot);
            ViewRect clockRect = activeSnapshot.ClockButtonRect!.Value;
            ViewRect controlCenterRect = activeSnapshot.ControlCenterRect!.Value;
            var layoutSnapshot = new TaskbarPillLayoutSnapshot(
                TaskbarRect: new ViewRect(0, clockRect.Top - 2, clockRect.Right + 20, clockRect.Bottom + 2),
                TrayNotifyRect: new ViewRect(controlCenterRect.Left - 200, clockRect.Top - 2, clockRect.Right + 20, clockRect.Bottom + 2),
                StartButtonRect: null,
                WidgetRect: null,
                AppListRect: null,
                TaskbarGeometry: activeSnapshot,
                AnchorPillNextToClock: true);

            ViewRect pillRect = calculator.Calculate(layoutSnapshot);
            Assert.True(controlCenterRect.Right <= pillRect.Left);
            Assert.True(pillRect.Right <= clockRect.Left);
            Assert.False(Overlaps(pillRect, clockRect));
            Assert.False(Overlaps(pillRect, controlCenterRect));
        }

        // Verify spacer collapses after Dispose.
        using var verifyLocator = new UiaTaskbarElementLocator();
        int? collapsedGap = null;
        var cleanupSw = Stopwatch.StartNew();
        while (cleanupSw.ElapsedMilliseconds < 2500)
        {
            verifyLocator.RequestRefresh();
            TaskbarPillGeometrySnapshot? afterDispose = verifyLocator.GetLatestSnapshot();
            if (afterDispose is { ClockButtonRect: { } clockAfter, ControlCenterRect: { } controlAfter })
            {
                int gap = clockAfter.Left - controlAfter.Right;
                if (gap < requestedWidth)
                {
                    collapsedGap = gap;
                    break;
                }
            }

            Thread.Sleep(75);
        }

        Assert.NotNull(collapsedGap);
        Assert.True(collapsedGap < requestedWidth);
    }

    [Fact]
    public void TaskbarPillWindow_LiveEndToEnd_RendersVisibleInClockSlot_AndCollapsesSpacerOnDispose()
    {
        if (!Environment.UserInteractive)
        {
            return;
        }

        string bridgeDllPath = Path.Combine(AppContext.BaseDirectory, Win32UiConstants.ShellBridgeDllFileName);
        if (!File.Exists(bridgeDllPath))
        {
            return;
        }

        using var locator = new UiaTaskbarElementLocator();
        TaskbarPillGeometrySnapshot? initialSnapshot = null;
        var initSw = Stopwatch.StartNew();
        while (initSw.ElapsedMilliseconds < 2000)
        {
            locator.RequestRefresh();
            initialSnapshot = locator.GetLatestSnapshot();
            if (initialSnapshot is { ClockButtonRect: not null, ControlCenterRect: not null })
            {
                break;
            }

            Thread.Sleep(50);
        }

        if (initialSnapshot is not { ClockButtonRect: { } initClock, ControlCenterRect: { } initControl })
        {
            return;
        }

        int baselineGap = initClock.Left - initControl.Right;

        using var bridge = new Win32ShellSpacerBridge(sourceDllPath: bridgeDllPath, versionTag: $"e2e-{Guid.NewGuid():N}");
        using var pillWindow = new TaskbarPillWindow(
            fullscreenProvider: new AlwaysNonFullscreenProvider(),
            enableNativeWindow: true,
            elementLocator: locator,
            shellSpacerBridge: bridge);

        Assert.NotEqual(nint.Zero, pillWindow.WindowHandle);

        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with { BatteryPercentage = 95 };
        pillWindow.Update(telemetry);

        ViewRect? livePillRect = null;
        ViewRect? liveClockRect = null;
        ViewRect? liveControlRect = null;

        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 3000)
        {
            pillWindow.HandleWindowMessage(Win32UiConstants.WmPillRefresh, IntPtr.Zero, IntPtr.Zero);
            TaskbarPillGeometrySnapshot? current = locator.GetLatestSnapshot();
            ViewRect? candidateRect = pillWindow.GetNativeWindowRect();

            if (pillWindow.IsNativeWindowVisible &&
                bridge.Status == ShellBridgeStatus.Active &&
                candidateRect is { Width: > 0, Height: > 0 } rect &&
                current is { ClockButtonRect: { } cRect, ControlCenterRect: { } ccRect } &&
                ccRect.Right <= rect.Left &&
                rect.Right <= cRect.Left)
            {
                livePillRect = rect;
                liveClockRect = cRect;
                liveControlRect = ccRect;
                break;
            }

            Thread.Sleep(75);
        }

        Assert.True(pillWindow.IsNativeWindowVisible);
        Assert.NotNull(livePillRect);
        Assert.NotNull(liveClockRect);
        Assert.NotNull(liveControlRect);
        Assert.True(liveControlRect.Value.Right <= livePillRect.Value.Left);
        Assert.True(livePillRect.Value.Right <= liveClockRect.Value.Left);
        Assert.False(Overlaps(livePillRect.Value, liveClockRect.Value));
        Assert.False(Overlaps(livePillRect.Value, liveControlRect.Value));

        pillWindow.Dispose();
        bridge.Dispose();

        Assert.Equal(nint.Zero, pillWindow.WindowHandle);
        Assert.False(pillWindow.IsNativeWindowVisible);
        Assert.Equal(ShellBridgeStatus.Uninitialized, bridge.Status);

        int? postDisposeGap = null;
        var cleanupSw = Stopwatch.StartNew();
        while (cleanupSw.ElapsedMilliseconds < 2500)
        {
            locator.RequestRefresh();
            TaskbarPillGeometrySnapshot? after = locator.GetLatestSnapshot();
            if (after is { ClockButtonRect: { } clockAfter, ControlCenterRect: { } controlAfter })
            {
                int gap = clockAfter.Left - controlAfter.Right;
                if (gap <= baselineGap + 4)
                {
                    postDisposeGap = gap;
                    break;
                }
            }

            Thread.Sleep(75);
        }

        Assert.NotNull(postDisposeGap);
        Assert.True(postDisposeGap <= baselineGap + 4);
    }

    private sealed class AlwaysNonFullscreenProvider : IFullscreenStateProvider
    {
        public bool IsFullscreenActive() => false;
    }

    private static bool Overlaps(ViewRect a, ViewRect b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;
}
