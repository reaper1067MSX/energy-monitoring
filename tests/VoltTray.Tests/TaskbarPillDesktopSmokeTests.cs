using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;
using VoltTray.UI.TaskbarPill;

namespace VoltTray.Tests;

[CollectionDefinition("LiveDesktop", DisableParallelization = true)]
public sealed class LiveDesktopCollectionDefinition
{
}

[Collection("LiveDesktop")]
[Trait("Category", "DesktopSmoke")]
public sealed partial class TaskbarPillDesktopSmokeTests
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

    [Fact]
    public void VoltTrayExe_FullProcessE2E_OpensVisiblePillInClockSlot_AndCleansUpProcessAndSpacerOnClose()
    {
        if (!Environment.UserInteractive)
        {
            return;
        }

        string exePath = Path.Combine(AppContext.BaseDirectory, "VoltTray.exe");
        string bridgeDllPath = Path.Combine(AppContext.BaseDirectory, Win32UiConstants.ShellBridgeDllFileName);
        if (!File.Exists(exePath) || !File.Exists(bridgeDllPath))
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
        string isolatedMutex = $@"Local\VoltTray_E2E_{Guid.NewGuid():N}";

        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = $"--sim --icon-mode large --mutex-name {isolatedMutex}",
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false
        });

        Assert.NotNull(process);

        nint pillHwnd = nint.Zero;
        nint hostHwnd = nint.Zero;
        ViewRect? livePillRect = null;
        ViewRect? liveClockRect = null;
        ViewRect? liveControlRect = null;

        try
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 5000)
            {
                Assert.False(process.HasExited);
                (nint foundPill, nint foundHost) = NativeWindowProbe.FindProcessWindows((uint)process.Id);
                locator.RequestRefresh();
                TaskbarPillGeometrySnapshot? current = locator.GetLatestSnapshot();

                if (foundPill != nint.Zero &&
                    foundHost != nint.Zero &&
                    NativeWindowProbe.IsVisible(foundPill) &&
                    NativeWindowProbe.TryGetRect(foundPill, out ViewRect rect) &&
                    rect is { Width: > 0, Height: > 0 } &&
                    current is { ClockButtonRect: { } cRect, ControlCenterRect: { } ccRect } &&
                    ccRect.Right <= rect.Left &&
                    rect.Right <= cRect.Left)
                {
                    pillHwnd = foundPill;
                    hostHwnd = foundHost;
                    livePillRect = rect;
                    liveClockRect = cRect;
                    liveControlRect = ccRect;
                    break;
                }

                Thread.Sleep(100);
            }

            Assert.NotEqual(nint.Zero, pillHwnd);
            Assert.NotEqual(nint.Zero, hostHwnd);
            Assert.NotNull(livePillRect);
            Assert.NotNull(liveClockRect);
            Assert.NotNull(liveControlRect);
            Assert.True(NativeWindowProbe.IsVisible(pillHwnd));
            Assert.True(liveControlRect.Value.Right <= livePillRect.Value.Left);
            Assert.True(livePillRect.Value.Right <= liveClockRect.Value.Left);
            Assert.False(Overlaps(livePillRect.Value, liveClockRect.Value));
            Assert.False(Overlaps(livePillRect.Value, liveControlRect.Value));

            Assert.True(NativeWindowProbe.PostClose(hostHwnd));
            Assert.True(process.WaitForExit(5000));
            Assert.Equal(0, process.ExitCode);
            Assert.False(NativeWindowProbe.IsExistingWindow(pillHwnd));

            int? restoredGap = null;
            int lastStatus = (int)ShellBridgeStatus.Uninitialized;
            int lastActiveWidthPx = 0;
            var cleanupSw = Stopwatch.StartNew();
            while (cleanupSw.ElapsedMilliseconds < 2500)
            {
                bool shmClean = true;
                try
                {
                    using MemoryMappedFile mmf = MemoryMappedFile.OpenExisting(Win32UiConstants.ShellBridgeSharedMemoryName);
                    using MemoryMappedViewAccessor view = mmf.CreateViewAccessor(0, 44, MemoryMappedFileAccess.Read);
                    lastActiveWidthPx = view.ReadInt32(16);
                    lastStatus = view.ReadInt32(20);
                    shmClean = lastStatus == (int)ShellBridgeStatus.Uninitialized && lastActiveWidthPx == 0;
                }
                catch (FileNotFoundException)
                {
                    lastStatus = (int)ShellBridgeStatus.Uninitialized;
                    lastActiveWidthPx = 0;
                }

                locator.RequestRefresh();
                TaskbarPillGeometrySnapshot? after = locator.GetLatestSnapshot();
                if (shmClean && after is { ClockButtonRect: { } clockAfter, ControlCenterRect: { } controlAfter })
                {
                    int gap = clockAfter.Left - controlAfter.Right;
                    if (gap == baselineGap)
                    {
                        restoredGap = gap;
                        break;
                    }
                }

                Thread.Sleep(75);
            }

            Assert.Equal((int)ShellBridgeStatus.Uninitialized, lastStatus);
            Assert.Equal(0, lastActiveWidthPx);
            Assert.Equal(baselineGap, restoredGap);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }

    private sealed class AlwaysNonFullscreenProvider : IFullscreenStateProvider
    {
        public bool IsFullscreenActive() => false;
    }

    private static bool Overlaps(ViewRect a, ViewRect b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;

    private static unsafe partial class NativeWindowProbe
    {
        private const uint WmClose = 0x0010u;

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private delegate int EnumWindowsProc(nint hwnd, nint lParam);

        [LibraryImport("user32.dll")]
        private static partial int EnumWindows(EnumWindowsProc lpEnumFunc, nint lParam);

        [LibraryImport("user32.dll")]
        private static partial uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        private static partial int GetClassNameW(nint hWnd, char* lpClassName, int nMaxCount);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool IsWindowVisible(nint hWnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool IsWindow(nint hWnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetWindowRect(nint hWnd, out NativeRect lpRect);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool PostMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

        public static (nint PillHwnd, nint HostHwnd) FindProcessWindows(uint targetPid)
        {
            nint pillHwnd = nint.Zero;
            nint hostHwnd = nint.Zero;
            char* buffer = stackalloc char[128];

            EnumWindows((hwnd, _) =>
            {
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != targetPid)
                {
                    return 1;
                }

                int len = GetClassNameW(hwnd, buffer, 128);
                if (len <= 0)
                {
                    return 1;
                }

                string className = new(buffer, 0, len);
                if (string.Equals(className, Win32UiConstants.TaskbarPillWindowClass, StringComparison.Ordinal))
                {
                    pillHwnd = hwnd;
                }
                else if (string.Equals(className, Win32UiConstants.TrayHostWindowClass, StringComparison.Ordinal))
                {
                    hostHwnd = hwnd;
                }

                return 1;
            }, nint.Zero);

            return (pillHwnd, hostHwnd);
        }

        public static bool IsVisible(nint hwnd) => IsWindowVisible(hwnd);

        public static bool IsExistingWindow(nint hwnd) => IsWindow(hwnd);

        public static bool PostClose(nint hwnd) => PostMessageW(hwnd, WmClose, nint.Zero, nint.Zero);

        public static bool TryGetRect(nint hwnd, out ViewRect rect)
        {
            if (GetWindowRect(hwnd, out NativeRect native))
            {
                rect = new ViewRect(native.Left, native.Top, native.Right, native.Bottom);
                return true;
            }

            rect = default;
            return false;
        }
    }
}
