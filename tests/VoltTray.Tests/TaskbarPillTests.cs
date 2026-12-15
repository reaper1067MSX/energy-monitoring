using VoltTray.Core.Telemetry;
using VoltTray.Hosting;
using VoltTray.Infrastructure.Settings;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;
using VoltTray.UI.TaskbarPill;
using VoltTray.UI.Tray;

namespace VoltTray.Tests;

public class TaskbarPillTests
{
    [Fact]
    public void ApplicationOptionsParser_TaskbarPillFlag_IsOptInAndRejectedWithInspect()
    {
        TrayMonitorLaunchOptions defaultOptions = Assert.IsType<TrayMonitorLaunchOptions>(ApplicationOptionsParser.Parse([]));
        Assert.False(defaultOptions.EnableTaskbarPill);

        TrayMonitorLaunchOptions enabledOptions = Assert.IsType<TrayMonitorLaunchOptions>(
            ApplicationOptionsParser.Parse(["--taskbar-pill"]));
        Assert.True(enabledOptions.EnableTaskbarPill);

        Assert.IsType<InvalidLaunchOptions>(ApplicationOptionsParser.Parse(["--inspect", "--taskbar-pill"]));
    }

    [Fact]
    public void TaskbarPillPlacementCalculator_Win11ColdBootEmptyTrayNotify_UsesFallbackCentersToStartAndClampsWidth()
    {
        var calculator = new TaskbarPillPlacementCalculator();
        var coldBootSnapshot = new TaskbarPillLayoutSnapshot(
            TaskbarRect: new ViewRect(0, 1032, 1920, 1080),
            TrayNotifyRect: new ViewRect(0, 0, 0, 0),
            StartButtonRect: new ViewRect(760, 1036, 800, 1076),
            WidgetRect: new ViewRect(8, 1036, 160, 1076),
            AppListRect: new ViewRect(800, 1036, 1120, 1076),
            PillWidth: 80,
            PillHeight: 34);

        ViewRect bounds = calculator.Calculate(coldBootSnapshot);
        Assert.Equal(80, bounds.Width);
        Assert.Equal(34, bounds.Height);
        Assert.Equal(1920 - 220 - 80, bounds.Left);
        Assert.Equal(1039, bounds.Top);
        Assert.True(bounds.Left >= coldBootSnapshot.AppListRect!.Value.Right + 6);

        var tightSnapshot = new TaskbarPillLayoutSnapshot(
            TaskbarRect: new ViewRect(0, 1032, 1920, 1080),
            TrayNotifyRect: new ViewRect(1700, 1032, 1920, 1080),
            StartButtonRect: new ViewRect(760, 1036, 800, 1076),
            WidgetRect: null,
            AppListRect: new ViewRect(800, 1036, 1600, 1076));

        ViewRect clamped = calculator.Calculate(tightSnapshot);
        Assert.True(clamped.Left >= 1606);
        Assert.True(clamped.Right <= 1694);
    }

    [Fact]
    public void TaskbarPillSurfaceRenderer_FillsPremultipliedArgbWithMinAlpha1_AndAdaptsToTaskbarTheme()
    {
        var renderer = new TaskbarPillSurfaceRenderer(TrayIconRasterizer.CreateDefault());
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault();

        uint[] darkPixels = renderer.RenderArgbPixels(telemetry, 80, 34, isLightTaskbar: false, dpi: 96);
        uint[] lightPixels = renderer.RenderArgbPixels(telemetry, 80, 34, isLightTaskbar: true, dpi: 96);
        uint[] hoveredPixels = renderer.RenderArgbPixels(telemetry, 80, 34, isLightTaskbar: false, dpi: 96, isHovered: true);
        Assert.NotEqual(darkPixels, hoveredPixels);

        string tooltip = TaskbarPillWindow.FormatTooltipText(telemetry);
        Assert.Contains("In 116.2V", tooltip, StringComparison.Ordinal);
        Assert.Contains("Out 116.2V", tooltip, StringComparison.Ordinal);
        Assert.DoesNotContain("%", tooltip, StringComparison.Ordinal);
        Assert.Contains("27.41V", tooltip, StringComparison.Ordinal);
        Assert.Contains("≈25m", tooltip, StringComparison.Ordinal);

        string shortModeTooltip = TooltipMessage.FromTelemetry(telemetry, TrayIconMode.Short).Format();
        Assert.Contains("Bat 100%", shortModeTooltip, StringComparison.Ordinal);

        Assert.Equal(80 * 34, darkPixels.Length);
        Assert.All(darkPixels, px =>
        {
            byte a = (byte)(px >> 24);
            byte r = (byte)((px >> 16) & 0xFF);
            byte g = (byte)((px >> 8) & 0xFF);
            byte b = (byte)(px & 0xFF);
            Assert.True(a >= 1);
            Assert.True(r <= a && g <= a && b <= a);
        });
        Assert.All(lightPixels, px =>
        {
            byte a = (byte)(px >> 24);
            byte r = (byte)((px >> 16) & 0xFF);
            byte g = (byte)((px >> 8) & 0xFF);
            byte b = (byte)(px & 0xFF);
            Assert.True(a >= 1);
            Assert.True(r <= a && g <= a && b <= a);
        });
        Assert.NotEqual(darkPixels, lightPixels);

        UpsTelemetry onBattery = telemetry with
        {
            State = UpsOperationalState.OnBattery,
            BatteryPercentage = 45,
            LoadPercentage = 80
        };
        uint[] onBatteryPixels = renderer.RenderArgbPixels(onBattery, 144, 48, isLightTaskbar: false, dpi: 96);
        Assert.NotEqual(darkPixels, onBatteryPixels);

        byte[] png = renderer.RenderPng(onBattery, 144, 48, isLightTaskbar: false, dpi: 96);
        Assert.True(png.Length > 200);
    }

    [Fact]
    public void TaskbarPillWindow_HandlesClicksFullscreenAutoHideDpiScalingAndTaskbarCreated()
    {
        var fullscreen = new ToggleableFullscreenProvider();
        using var pill = new TaskbarPillWindow(
            new TaskbarPillPlacementCalculator(),
            new TaskbarPillSurfaceRenderer(TrayIconRasterizer.CreateDefault()),
            fullscreen,
            isLightTaskbarProvider: () => false,
            enableNativeWindow: false);

        int leftClicks = 0;
        int rightClicks = 0;
        pill.OnPillLeftClicked += () => leftClicks++;
        pill.OnPillRightClicked += () => rightClicks++;

        UpsTelemetry telemetry = UpsTelemetry.CreateDefault();
        pill.Update(telemetry);
        Assert.True(pill.IsVisible);
        Assert.Equal(80, pill.CurrentBounds.Width);
        Assert.Equal(34, pill.CurrentBounds.Height);

        const uint wmLButtonUp = 0x0202;
        const uint wmRButtonUp = 0x0205;
        const uint wmDpiChanged = 0x02E0;

        Assert.True(pill.HandleWindowMessage(wmLButtonUp, IntPtr.Zero, IntPtr.Zero));
        Assert.True(pill.HandleWindowMessage(wmRButtonUp, IntPtr.Zero, IntPtr.Zero));
        Assert.Equal(1, leftClicks);
        Assert.Equal(1, rightClicks);

        Assert.True(pill.HandleWindowMessage(wmDpiChanged, (IntPtr)144, IntPtr.Zero));
        Assert.Equal(144, pill.CurrentDpi);
        Assert.Equal(120, pill.CurrentBounds.Width);
        Assert.Equal(51, pill.CurrentBounds.Height);

        pill.HandleTaskbarCreated();
        Assert.Equal(1, pill.TaskbarRecoveryCount);
        Assert.True(pill.IsVisible);

        fullscreen.IsFullscreen = true;
        pill.Update(telemetry);
        Assert.False(pill.IsVisible);
    }

    [Fact]
    public void TaskbarPillSubscriber_UpdatesPillToPaused_WhenMonitoringStatusChangesToPaused()
    {
        var boundary = new VoltTray.Infrastructure.Diagnostics.SafeExecutionMiddleware(
            new VoltTray.Infrastructure.Diagnostics.InProcessTelemetryProbe());
        var bus = new VoltTray.Core.Events.InProcessEventBus(boundary);
        var pill = new RecordingPillView();
        var lifecycle = new StubLifecycle();
        using var subscriber = new VoltTray.Subscribers.TaskbarPillSubscriber(bus, pill, lifecycle, () => true);

        bus.Publish(new VoltTray.Core.Events.MonitoringStatusChanged(UpsOperationalState.Paused));

        Assert.NotNull(pill.LastTelemetry);
        Assert.Equal(UpsOperationalState.Paused, pill.LastTelemetry.State);
    }

    [Fact]
    public void Win32FullscreenStateProvider_CoversMonitor_DetectsBorderlessFullscreenAndIgnoresShellOrMaximized()
    {
        var monitor = new ViewRect(0, 0, 1920, 1080);

        // Borderless fullscreen remote app (e.g. HelpWire) covering full monitor
        Assert.True(Win32FullscreenStateProvider.CoversMonitor(new ViewRect(0, 0, 1920, 1080), monitor, "HelpWireWindowClass"));
        Assert.True(Win32FullscreenStateProvider.CoversMonitor(new ViewRect(-2, -2, 1922, 1082), monitor, "Chrome_WidgetWin_1"));

        // Standard maximized window stops at taskbar work area
        Assert.False(Win32FullscreenStateProvider.CoversMonitor(new ViewRect(0, 0, 1920, 1032), monitor, "Chrome_WidgetWin_1"));

        // Desktop, taskbar, and VoltTray windows must never trigger fullscreen suppression
        Assert.False(Win32FullscreenStateProvider.CoversMonitor(monitor, monitor, "Progman"));
        Assert.False(Win32FullscreenStateProvider.CoversMonitor(monitor, monitor, "WorkerW"));
        Assert.False(Win32FullscreenStateProvider.CoversMonitor(monitor, monitor, "Shell_TrayWnd"));
        Assert.False(Win32FullscreenStateProvider.CoversMonitor(monitor, monitor, "VoltTray_TaskbarPill"));
    }

    [Fact]
    public void TooltipTaskbarPillDecorator_DelegatesFormattedMessageAndHoverLifecycleToProvider()
    {
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with
        {
            InputVoltageAc = 119.5,
            OutputVoltageAc = 119.5,
            BatteryPercentage = 88
        };

        var fakeProvider = new FakeTooltipProvider();
        var pillWindow = new TaskbarPillWindow(
            fullscreenProvider: new ToggleableFullscreenProvider(),
            enableNativeWindow: false);
        using var decorator = new TooltipTaskbarPillDecorator(pillWindow, fakeProvider);

        decorator.Update(telemetry);
        Assert.NotNull(fakeProvider.LastMessage);
        string formattedLarge = fakeProvider.LastMessage.Value.Format();
        Assert.Contains("In 119.5V · Out 119.5V", formattedLarge, StringComparison.Ordinal);
        Assert.DoesNotContain("88%", formattedLarge, StringComparison.Ordinal);
        Assert.Contains("Bat 88%", fakeProvider.LastMessage.Value.Format(TrayIconMode.Short), StringComparison.Ordinal);

        pillWindow.HandleWindowMessage(0x0200, IntPtr.Zero, IntPtr.Zero);
        Assert.Equal(1, fakeProvider.ShowCount);

        pillWindow.HandleWindowMessage(0x02A3, IntPtr.Zero, IntPtr.Zero);
        Assert.Equal(1, fakeProvider.HideCount);

        decorator.Hide();
        Assert.Equal(2, fakeProvider.HideCount);
    }

    [Fact]
    public void TooltipSubscriber_PubSub_PushesFormattedTooltipMessageToContentSink()
    {
        var eventBus = new VoltTray.Core.Events.InProcessEventBus(new NoOpExecutionBoundary());
        var sink = new FakeTooltipProvider();
        var lifecycle = new StubLifecycle();
        using var subscriber = new VoltTray.Subscribers.TooltipSubscriber(eventBus, sink, lifecycle);

        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with
        {
            InputVoltageAc = 121.0,
            OutputVoltageAc = 121.0,
            BatteryPercentage = 95
        };

        eventBus.Publish(new VoltTray.Core.Events.TelemetryReceived(telemetry, DateTimeOffset.UtcNow));

        Assert.NotNull(sink.CurrentMessage);
        string formattedSubscriberLarge = sink.CurrentMessage.Value.Format();
        Assert.Contains("In 121.0V · Out 121.0V", formattedSubscriberLarge, StringComparison.Ordinal);
        Assert.DoesNotContain("95%", formattedSubscriberLarge, StringComparison.Ordinal);
        Assert.Contains("Bat 95%", sink.CurrentMessage.Value.Format(TrayIconMode.Short), StringComparison.Ordinal);
    }

    private sealed class NoOpExecutionBoundary : VoltTray.Core.Diagnostics.IExecutionBoundary
    {
        public VoltTray.Shared.Result Execute(Action action, string operationName)
        {
            action();
            return VoltTray.Shared.Result.Success();
        }

        public async Task<VoltTray.Shared.Result<T>> ExecuteAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            string operationName,
            CancellationToken cancellationToken = default)
        {
            return VoltTray.Shared.Result<T>.Success(await operation(cancellationToken));
        }
    }

    private sealed class FakeTooltipProvider : ITaskbarTooltipProvider
    {
        public TooltipMessage? CurrentMessage { get; private set; }
        public bool IsRegistered => true;
        public bool IsVisible => ShowCount > HideCount;
        public TooltipMessage? LastMessage => CurrentMessage;
        public int ShowCount { get; private set; }
        public int HideCount { get; private set; }

        public void Attach(nint ownerWindowHandle) { }
        public void Update(TooltipMessage message) => CurrentMessage = message;
        public void ShowAt(ViewRect anchorBounds) => ShowCount++;
        public void Hide() => HideCount++;
        public void EnsureTopmost() { }
        public void Dispose() { }
    }

    private sealed class RecordingPillView : ITaskbarPillView
    {
        public event Action? OnPillLeftClicked { add { } remove { } }
        public event Action? OnPillRightClicked { add { } remove { } }
        public bool IsVisible { get; private set; }
        public int CurrentDpi => 96;
        public ViewRect CurrentBounds => default;
        public UpsTelemetry? LastTelemetry { get; private set; }

        public void Update(UpsTelemetry telemetry)
        {
            LastTelemetry = telemetry;
            IsVisible = true;
        }

        public void Hide() => IsVisible = false;
        public void HandleTaskbarCreated() { }
        public void Dispose() { }
    }

    private sealed class StubLifecycle : VoltTray.IHostLifecycle
    {
        public UpsTelemetry? CurrentTelemetry => UpsTelemetry.CreateDefault();
        public VoltTray.Core.Events.IEventBus EventBus => throw new NotSupportedException();
        public VoltTray.Core.Safety.ShutdownCoordinator ShutdownCoordinator => throw new NotSupportedException();
        public Action? ExitAction { get; set; }
        public void Start(int intervalMs = 2000) { }
        public void Stop() { }
        public void TogglePopoverFromTray(ViewRect? anchorOverride = null) { }
        public void OpenContextMenuFromTray() { }
        public void Dispose() { }
    }

    private sealed class ToggleableFullscreenProvider : IFullscreenStateProvider
    {
        public bool IsFullscreen { get; set; }
        public bool IsFullscreenActive() => IsFullscreen;
    }

    [Fact]
    public void TaskbarPillPlacementCalculator_ClockSlotMode_PlacesPillBetweenControlCenterAndClockWithoutOverlap()
    {
        var calculator = new TaskbarPillPlacementCalculator();
        ViewRect controlCenter = new(1650, 1034, 1710, 1078);
        ViewRect clockButton = new(1810, 1034, 1900, 1078);
        ViewRect spacer = new(1716, 1034, 1804, 1078);

        var snapshot = new TaskbarPillLayoutSnapshot(
            TaskbarRect: new ViewRect(0, 1032, 1920, 1080),
            TrayNotifyRect: new ViewRect(1500, 1032, 1920, 1080),
            StartButtonRect: new ViewRect(800, 1032, 848, 1080),
            WidgetRect: null,
            AppListRect: null,
            PillWidth: 80,
            PillHeight: 34,
            TaskbarGeometry: new TaskbarPillGeometrySnapshot(
                ClockButtonRect: clockButton,
                ControlCenterRect: controlCenter,
                ClockSpacerRect: spacer,
                IsClockSpacerActive: true),
            AnchorPillNextToClock: true);

        ViewRect result = calculator.Calculate(snapshot);

        int gap = Win32UiConstants.PillEdgeGapPx;
        Assert.Equal(80, result.Width);
        Assert.Equal(34, result.Height);
        Assert.True(result.Left >= controlCenter.Right + gap);
        Assert.True(result.Right <= clockButton.Left - gap);
    }

    [Fact]
    public void TaskbarPillPlacementCalculator_ClockSlotFallbacks_UseTrayLeftModeWhenSpacerInactiveGapNarrowOrDisabled()
    {
        var calculator = new TaskbarPillPlacementCalculator();
        ViewRect trayNotify = new(1500, 1032, 1920, 1080);
        ViewRect controlCenter = new(1650, 1034, 1710, 1078);
        ViewRect clockButton = new(1810, 1034, 1900, 1078);
        int expectedTrayLeft = trayNotify.Left - 80 - Win32UiConstants.PillEdgeGapPx;

        // (a) Spacer inactive and absent
        var inactiveSpacer = new TaskbarPillLayoutSnapshot(
            TaskbarRect: new ViewRect(0, 1032, 1920, 1080),
            TrayNotifyRect: trayNotify,
            StartButtonRect: null,
            WidgetRect: null,
            AppListRect: null,
            TaskbarGeometry: new TaskbarPillGeometrySnapshot(clockButton, controlCenter, null, IsClockSpacerActive: false),
            AnchorPillNextToClock: true);
        Assert.Equal(expectedTrayLeft, calculator.Calculate(inactiveSpacer).Left);

        // (b) Gap too narrow between ControlCenter and Clock
        ViewRect narrowClock = new(1750, 1034, 1840, 1078);
        var narrowGap = inactiveSpacer with
        {
            TaskbarGeometry = new TaskbarPillGeometrySnapshot(narrowClock, controlCenter, new ViewRect(1712, 1034, 1748, 1078), true)
        };
        Assert.Equal(expectedTrayLeft, calculator.Calculate(narrowGap).Left);

        // (c) AnchorPillNextToClock disabled
        var disabledAnchor = inactiveSpacer with
        {
            TaskbarGeometry = new TaskbarPillGeometrySnapshot(clockButton, controlCenter, new ViewRect(1716, 1034, 1804, 1078), true),
            AnchorPillNextToClock = false
        };
        Assert.Equal(expectedTrayLeft, calculator.Calculate(disabledAnchor).Left);
    }

    [Fact]
    public void JsonUserSettingsStore_RoundTripsAnchorPillNextToClock_AndDefaultsToTrue()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string settingsPath = Path.Combine(tempDir, "settings.json");
        try
        {
            var store = new JsonUserSettingsStore(settingsPath);
            UserSettings initial = store.Load();
            Assert.True(initial.AnchorPillNextToClock);

            store.Save(initial with { AnchorPillNextToClock = false });
            UserSettings reloaded = store.Load();
            Assert.False(reloaded.AnchorPillNextToClock);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void TrayMonitorBootstrapper_ResolveInitialIconMode_DefaultsToLargeWhenUnset()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-bootstrap-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string settingsPath = Path.Combine(tempDir, "settings.json");
        try
        {
            var store = new JsonUserSettingsStore(settingsPath);
            var options = Assert.IsType<TrayMonitorLaunchOptions>(ApplicationOptionsParser.Parse([]));
            UserSettings settings = store.Load();

            TrayIconMode resolved = TrayMonitorBootstrapper.ResolveInitialIconMode(options, store, settings);
            Assert.Equal(TrayIconMode.Large, resolved);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Win32ShellSpacerBridge_MissingDll_FallsBackUnavailableWithoutThrowing()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-bridge-{Guid.NewGuid():N}");
        try
        {
            using var bridge = new Win32ShellSpacerBridge(
                sourceDllPath: Path.Combine(tempDir, "missing", "VoltTray.ShellBridge.dll"),
                stagingRootDir: Path.Combine(tempDir, "staging"),
                versionTag: "1.1.0.0");

            bridge.EnsureAttached(92, 34);
            Assert.Equal(ShellBridgeStatus.FallbackUnavailable, bridge.Status);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Win32ShellSpacerBridge_TryStageBridgeDll_StagesCurrentVersionAndPrunesOldFolders()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-stage-{Guid.NewGuid():N}");
        string sourceDll = Path.Combine(tempDir, "VoltTray.ShellBridge.dll");
        string stagingRoot = Path.Combine(tempDir, "staging");
        string staleDir = Path.Combine(stagingRoot, "0.9.0.0");
        Directory.CreateDirectory(staleDir);
        File.WriteAllText(Path.Combine(staleDir, "old.txt"), "stale");
        File.WriteAllBytes(sourceDll, [1, 2, 3, 4]);

        try
        {
            using var bridge = new Win32ShellSpacerBridge(
                sourceDllPath: sourceDll,
                stagingRootDir: stagingRoot,
                versionTag: "1.1.0.0");

            string? staged = bridge.TryStageBridgeDll();
            Assert.NotNull(staged);
            Assert.True(File.Exists(staged));
            Assert.False(Directory.Exists(staleDir));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void TaskbarPillPlacementCalculator_MultiMonitorNegativeCoordinates_PlacesClockSlotAccuratelyWithoutOverlap()
    {
        var calculator = new TaskbarPillPlacementCalculator();
        ViewRect taskbarRect = new(-1920, 1032, 0, 1080);
        ViewRect controlCenter = new(-250, 1032, -226, 1080);
        ViewRect clockButton = new(-126, 1032, -56, 1080);

        var snapshot = new TaskbarPillLayoutSnapshot(
            TaskbarRect: taskbarRect,
            TrayNotifyRect: new ViewRect(-500, 1032, 0, 1080),
            StartButtonRect: new ViewRect(-1100, 1032, -1052, 1080),
            WidgetRect: null,
            AppListRect: null,
            TaskbarGeometry: new TaskbarPillGeometrySnapshot(
                ClockButtonRect: clockButton,
                ControlCenterRect: controlCenter,
                ClockSpacerRect: null,
                IsClockSpacerActive: true),
            AnchorPillNextToClock: true);

        ViewRect result = calculator.Calculate(snapshot);

        int gap = Win32UiConstants.PillEdgeGapPx;
        Assert.Equal(Win32UiConstants.PillDefaultWidthPx, result.Width);
        Assert.Equal(Win32UiConstants.PillDefaultHeightPx, result.Height);
        Assert.True(result.Left >= controlCenter.Right + gap);
        Assert.True(result.Right <= clockButton.Left - gap);
    }

    [Fact]
    public void ApplicationOptionsParser_MutexNameFlag_ParsesForTrayAndRejectsWithInspect()
    {
        TrayMonitorLaunchOptions options = Assert.IsType<TrayMonitorLaunchOptions>(
            ApplicationOptionsParser.Parse(["--sim", "--mutex-name", @"Local\VoltTray_Test_123"]));
        Assert.Equal(@"Local\VoltTray_Test_123", options.MutexName);

        Assert.IsType<InvalidLaunchOptions>(
            ApplicationOptionsParser.Parse(["--inspect", "--mutex-name", @"Local\VoltTray_Test_123"]));
    }

    [Fact]
    public void TaskbarPillWindow_SetCursor_HandlesClientAreaAndIgnoresNonClient()
    {
        using var pill = new TaskbarPillWindow(enableNativeWindow: false);
        const uint wmSetCursor = 0x0020u;
        const nint htClient = 1;
        const nint htCaption = 2;

        Assert.True(pill.HandleWindowMessage(wmSetCursor, IntPtr.Zero, htClient));
        Assert.False(pill.HandleWindowMessage(wmSetCursor, IntPtr.Zero, htCaption));
    }

    [Fact]
    public void TaskbarPillWindow_FullscreenSuppression_PreservesSpacer_AndRecoversOnTimer()
    {
        var fullscreen = new ToggleableFullscreenProvider { IsFullscreen = false };
        var spacer = new RecordingShellSpacerBridge();
        using var pill = new TaskbarPillWindow(
            fullscreenProvider: fullscreen,
            enableNativeWindow: false,
            shellSpacerBridge: spacer);

        UpsTelemetry telemetry = UpsTelemetry.CreateDefault();
        pill.Update(telemetry);
        Assert.True(pill.IsVisible);

        fullscreen.IsFullscreen = true;
        pill.Update(telemetry);
        Assert.False(pill.IsVisible);
        Assert.DoesNotContain(spacer.UpdatedWidths, w => w == 0);

        fullscreen.IsFullscreen = false;
        const uint wmTimer = 0x0113u;
        Assert.True(pill.HandleWindowMessage(wmTimer, (IntPtr)Win32UiConstants.PillFullscreenCheckTimerId, IntPtr.Zero));
        Assert.True(pill.IsVisible);

        Assert.True(pill.HandleWindowMessage(Win32UiConstants.WmPillHide, IntPtr.Zero, IntPtr.Zero));
        Assert.False(pill.IsVisible);
        Assert.Contains(0, spacer.UpdatedWidths);
    }

    private sealed class RecordingShellSpacerBridge : IShellSpacerBridge
    {
        public ShellBridgeStatus Status => ShellBridgeStatus.Active;
        public List<int> UpdatedWidths { get; } = [];

        public void EnsureAttached(int requestedWidthPx, int requestedHeightPx) { }
        public void UpdateDimensions(int requestedWidthPx, int requestedHeightPx) => UpdatedWidths.Add(requestedWidthPx);
        public void Detach() { }
        public void Dispose() { }
    }
}
