using VoltTray.UI.Tray;
using VoltTray.UI.Popover;
using VoltTray.UI.Dialogs;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Safety;
using System.Diagnostics;
using System.Runtime.InteropServices;
using VoltTray.Hosting;
using VoltTray.Infrastructure.Diagnostics;
using VoltTray.Shared;
using VoltTray.Tests.ObjectMothers;
using VoltTray.UI.Models;

namespace VoltTray.Tests;

public class HostLifecycleTests
{
    [DllImport("psapi.dll")] private static extern bool EmptyWorkingSet(IntPtr hProcess);

    private sealed class MockUpsPort : IUpsDevicePort
    {
        public bool IsConnected { get; set; } = true;
        public string? ActiveDevicePath => IsConnected ? "MockPath" : null;
        public int DisconnectCalls { get; private set; }
        public int TryConnectCalls { get; private set; }
        public int ToggleBeeperCalls { get; private set; }
        public int TriggerSelfTestCalls { get; private set; }
        public UpsTelemetry? NextTelemetry { get; set; }
        public bool ToggleBeeperResult { get; set; } = true;
        public bool TriggerSelfTestResult { get; set; } = true;
        public bool TryConnect(string? p = null) { TryConnectCalls++; IsConnected = true; return true; }
        public Task<Result<string>> ConnectAsync(string? p = null, CancellationToken ct = default)
        {
            TryConnect(p);
            return Task.FromResult(Result<string>.Success("MockPath"));
        }
        public void Disconnect() { DisconnectCalls++; IsConnected = false; }
        public Task<UpsTelemetry?> ReadTelemetryAsync(DateTimeOffset? now = null, CancellationToken ct = default) => Task.FromResult(NextTelemetry);
        public Task<bool> ToggleBeeperAsync(CancellationToken ct = default) { ToggleBeeperCalls++; return Task.FromResult(ToggleBeeperResult); }
        public Task<bool> TriggerSelfTestAsync(CancellationToken ct = default) { TriggerSelfTestCalls++; return Task.FromResult(TriggerSelfTestResult); }
        public void Dispose() => Disconnect();
    }
    private sealed class MockTrayIcon : ITrayIconView
    {
        public event Action? OnTrayIconClicked;
        public event Action? OnContextMenuRequested;
        public event Action? OnGracefulShutdownRequested;

        public UpsOperationalState? LastState { get; set; }
        public int LastBatteryPct { get; set; }
        public string? LastTooltip { get; set; }
        public ViewRect? IconRect { get; set; }

        public void UpdateIcon(UpsOperationalState s, int b, int dpi)
        {
            LastState = s;
            LastBatteryPct = b;
        }

        public void SetTooltip(string text) => LastTooltip = text;
        public void Recreate() { }
        public ViewRect? TryGetIconRect() => IconRect;
        public void RaiseTrayIconClicked() => OnTrayIconClicked?.Invoke();
        public void RaiseContextMenuRequested() => OnContextMenuRequested?.Invoke();
        public void RaiseGracefulShutdownRequested() => OnGracefulShutdownRequested?.Invoke();
        public void Dispose() { }
    }

    private sealed class MockPopover : IPopoverView
    {
        public event Action? OnSelfTestRequested;
        public event Action? OnToggleBeeperRequested;
        public event Action? OnThemeToggleRequested;
        public event Action? OnRetryUsbScanRequested;

        public bool IsVisible { get; set; }
        public UITheme CurrentTheme { get; set; } = UITheme.Dark;
        public UpsTelemetry? LastTelemetry { get; set; }
        public ViewRect? LastIconRect { get; private set; }
        public TaskbarEdge? LastEdge { get; private set; }
        public ViewRect? LastWorkArea { get; private set; }

        public void Show(UpsTelemetry t, UITheme th, ViewRect r, TaskbarEdge e, ViewRect w)
        {
            IsVisible = true;
            LastTelemetry = t;
            CurrentTheme = th;
            LastIconRect = r;
            LastEdge = e;
            LastWorkArea = w;
        }

        public void Hide() => IsVisible = false;
        public void RaiseSelfTestRequested() => OnSelfTestRequested?.Invoke();
        public void RaiseToggleBeeperRequested() => OnToggleBeeperRequested?.Invoke();
        public void RaiseThemeToggleRequested() => OnThemeToggleRequested?.Invoke();
        public void RaiseRetryUsbScanRequested() => OnRetryUsbScanRequested?.Invoke();
        public void Dispose() => Hide();
    }

    private sealed class FakeScreenPlacementProvider(ViewRect workArea, TaskbarEdge edge) : IScreenPlacementProvider
    {
        public (ViewRect WorkArea, TaskbarEdge Edge) GetWorkAreaForAnchor(ViewRect anchorRect)
        {
            return (workArea, edge);
        }
    }
    private sealed class FakeShutdownPort : ISafetyShutdownPort { public int Calls { get; private set; } public bool InitiateShutdown(bool d, string r) { Calls++; return true; } public bool AbortShutdown() => true; }
    private sealed class FakeNotificationPort : INotificationPort
    {
        public event Action<string>? NotificationActivated;
        public List<(string Title, string Message, NotificationSeverity Severity, NotificationKind Kind)> Sent { get; } = new();
        public void ShowNotification(string t, string m, NotificationSeverity s) => Sent.Add((t, m, s, NotificationKind.Generic));
        public void ShowNotification(string t, string m, NotificationSeverity s, NotificationKind k) => Sent.Add((t, m, s, k));
        public void RaiseActivated(string arg) => NotificationActivated?.Invoke(arg);
    }
    private sealed class MockCriticalAlertView : ICriticalAlertView
    {
        public bool IsVisible { get; private set; }
        public CriticalAlertContext? LastContext { get; private set; }
        public int DismissCount { get; private set; }
        public event Action? OnPostponeRequested;
        public event Action? OnShutdownNowRequested;
        public void UpdateWarning(CriticalAlertContext context) { IsVisible = true; LastContext = context; }
        public void Dismiss() { IsVisible = false; DismissCount++; }
        public void RaisePostpone() => OnPostponeRequested?.Invoke();
        public void RaiseShutdownNow() => OnShutdownNowRequested?.Invoke();
        public void Dispose() => Dismiss();
    }
    private sealed class MockExitDialog : IExitDialogView { public ExitDialogResult Result { get; set; } = ExitDialogResult.Cancel; public ExitDialogResult Show(UITheme t, nint o = 0) => Result; }

    private static UpsTelemetry LineNormalTelemetry => TelemetryMother.CreateLineNormal(loadPct: 14, activeWatts: 126, runtimeMinutes: 25);
    private static UpsTelemetry OutageLowTelemetry => TelemetryMother.CreateBatteryLow();

    [Fact]
    public void SingleInstance_AllowsFirst_AndRejectsSecondary()
    {
        string name = $@"Global\VoltTray_Test_{Guid.NewGuid():N}";
        using var first = SingleInstanceManager.TryAcquire(name);
        using var second = SingleInstanceManager.TryAcquire(name);
        Assert.NotNull(first); Assert.Null(second);
        first.ReleaseMutex(); first.Dispose();
        using var third = SingleInstanceManager.TryAcquire(name);
        Assert.NotNull(third); third.ReleaseMutex();
    }

    [Fact]
    public async Task Lifecycle_PollCycle_DecodesTelemetry_AndDispatchesToTray()
    {
        using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover { IsVisible = false };
        using var lifecycle = new HostLifecycle(port, tray, popover);
        await lifecycle.StepAsync();
        Assert.Equal(UpsOperationalState.LineNormal, tray.LastState);
        Assert.Equal(100, tray.LastBatteryPct);
        Assert.Contains("Online", tray.LastTooltip);
        Assert.Null(popover.LastTelemetry);
    }

    [Fact]
    public async Task Lifecycle_PollCycle_WhenPopoverVisible_DispatchesTelemetry()
    {
        using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover { IsVisible = true };
        using var lifecycle = new HostLifecycle(port, tray, popover);
        await lifecycle.StepAsync();
        Assert.NotNull(popover.LastTelemetry);
        Assert.Equal(14, popover.LastTelemetry.LoadPercentage);
        Assert.Equal(126, popover.LastTelemetry.ActiveLoadWatts);
    }

    [Fact]
    public async Task Lifecycle_ShutdownCoordinator_EvaluatesSafetyDebounce()
    {
        using var port = new MockUpsPort { NextTelemetry = OutageLowTelemetry };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        var shutdown = new FakeShutdownPort();
        using var lifecycle = new HostLifecycle(port, shutdown, new FakeNotificationPort(), tray, popover);
        lifecycle.ShutdownCoordinator.DryRun = false;
        await lifecycle.StepAsync(); Assert.Equal(0, shutdown.Calls);
        await lifecycle.StepAsync(); Assert.Equal(1, shutdown.Calls);
    }

    [Fact]
    public async Task Lifecycle_CommunicationFailure_After3Attempts_SetsCommLostState()
    {
        using var port = new MockUpsPort { NextTelemetry = null };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        using var lifecycle = new HostLifecycle(port, tray, popover);
        for (int i = 0; i < 3; i++) await lifecycle.StepAsync();
        Assert.Equal(UpsOperationalState.CommunicationsLost, tray.LastState);
        Assert.Contains("No Communication", tray.LastTooltip);
    }

    [Fact]
    public void Lifecycle_Pause_ReleasesUsbPortImmediately_AndSetsPausedState()
    {
        using var port = new MockUpsPort();
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        using var lifecycle = new HostLifecycle(port, tray, popover);
        lifecycle.Pause(TimeSpan.FromMinutes(15));
        Assert.True(lifecycle.IsPaused); Assert.True(port.DisconnectCalls >= 1);
        Assert.Equal(UpsOperationalState.Paused, tray.LastState); Assert.Contains("Paused", tray.LastTooltip);
        lifecycle.Resume();
        Assert.False(lifecycle.IsPaused); Assert.True(port.TryConnectCalls >= 1);
    }

    [Fact]
    public async Task Lifecycle_AutoResumeTimer_ResumesAfterElapsedDuration()
    {
        using var port = new MockUpsPort();
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        using var lifecycle = new HostLifecycle(port, tray, popover);
        lifecycle.Pause(TimeSpan.FromMilliseconds(50));
        Assert.True(lifecycle.IsPaused);
        await Task.Delay(120);
        Assert.False(lifecycle.IsPaused); Assert.True(port.TryConnectCalls >= 1);
    }

    [Fact]
    public void Lifecycle_ExitDialog_PauseAndCloseActions()
    {
        using var port = new MockUpsPort();
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        var dialog = new MockExitDialog();
        using var lifecycle = new HostLifecycle(port, null, null, tray, popover, dialog);
        bool exitRequested = false;
        lifecycle.ExitAction = () => exitRequested = true;
        dialog.Result = ExitDialogResult.Pause;
        Assert.Equal(ExitDialogResult.Pause, lifecycle.ShowExitDialog()); Assert.True(lifecycle.IsPaused);
        dialog.Result = ExitDialogResult.Close;
        Assert.Equal(ExitDialogResult.Close, lifecycle.ShowExitDialog()); Assert.True(exitRequested);
    }

    [Fact]
    public async Task MemorySLA_StandbyPrivateWorkingSet_RemainsUnder25MB()
    {
        using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover { IsVisible = false };
        using var lifecycle = new HostLifecycle(port, tray, popover);
        for (int i = 0; i < 5; i++) await lifecycle.StepAsync();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        var proc = Process.GetCurrentProcess(); EmptyWorkingSet(proc.Handle); proc.Refresh();
        Assert.True(proc.WorkingSet64 < 25L * 1024 * 1024, $"WS: {proc.WorkingSet64 / (1024 * 1024)} MB");
        Assert.True(proc.PrivateMemorySize64 < 25L * 1024 * 1024, $"Priv: {proc.PrivateMemorySize64 / (1024 * 1024)} MB");
    }

    [Fact]
    public async Task MemorySLA_ActivePopover_RemainsUnder80MB()
    {
        using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover { IsVisible = true };
        using var lifecycle = new HostLifecycle(port, tray, popover);
        for (int i = 0; i < 15; i++) await lifecycle.StepAsync();
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        var proc = Process.GetCurrentProcess(); proc.Refresh();
        Assert.True(proc.WorkingSet64 < 80L * 1024 * 1024, $"WS: {proc.WorkingSet64 / (1024 * 1024)} MB");
    }

    [Fact]
    public async Task EventedViewInterfaces_HandleTrayPopoverAndExitDialogActionsWithoutDowncasts()
    {
        using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        var dialog = new MockExitDialog { Result = ExitDialogResult.Pause };
        var placement = new FakeScreenPlacementProvider(new ViewRect(0, 48, 2560, 1440), TaskbarEdge.Top);

        using var lifecycle = new HostLifecycle(
            port,
            null,
            null,
            tray,
            popover,
            dialog,
            placement);

        await lifecycle.StepAsync();
        tray.RaiseTrayIconClicked();
        Assert.True(popover.IsVisible);

        tray.RaiseTrayIconClicked();
        Assert.False(popover.IsVisible);

        popover.RaiseToggleBeeperRequested();
        popover.RaiseSelfTestRequested();
        Assert.Equal(1, port.ToggleBeeperCalls);
        Assert.Equal(1, port.TriggerSelfTestCalls);

        tray.RaiseContextMenuRequested();
        Assert.True(lifecycle.IsPaused);
    }

    [Fact]
    public async Task Placement_UsesFakeScreenPlacementProviderWorkAreaAndTopTaskbarEdge()
    {
        var monitorWorkArea = new ViewRect(0, 48, 2560, 1440);
        var liveTrayIconRect = new ViewRect(2410, 8, 2434, 32);
        using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
        using var tray = new MockTrayIcon { IconRect = liveTrayIconRect };
        using var popover = new MockPopover();
        var placement = new FakeScreenPlacementProvider(monitorWorkArea, TaskbarEdge.Top);

        using var lifecycle = new HostLifecycle(
            port,
            null,
            null,
            tray,
            popover,
            null,
            placement);

        await lifecycle.StepAsync();
        tray.RaiseTrayIconClicked();

        Assert.True(popover.IsVisible);
        Assert.Equal(liveTrayIconRect, popover.LastIconRect);
        Assert.Equal(monitorWorkArea, popover.LastWorkArea);
        Assert.Equal(TaskbarEdge.Top, popover.LastEdge);
    }

    [Fact]
    public async Task PollOnceAsync_QuarantinesImplausibleFrequency_PreservingLastKnownGoodAndSuppressingShutdown()
    {
        string tempDiagnosticsDir = Path.Combine(Path.GetTempPath(), $"volttray-host-diag-{Guid.NewGuid():N}");
        try
        {
            var probe = new InProcessTelemetryProbe(tempDiagnosticsDir);
            var shutdown = new FakeShutdownPort();
            var notifications = new FakeNotificationPort();
            using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
            using var tray = new MockTrayIcon();
            using var popover = new MockPopover();

            using var lifecycle = new HostLifecycle(
                port,
                shutdown,
                notifications,
                tray,
                popover,
                null,
                null,
                probe);

            lifecycle.ShutdownCoordinator.DryRun = false;

            UpsTelemetry? healthy = await lifecycle.StepAsync();
            Assert.NotNull(healthy);
            Assert.Same(healthy, lifecycle.CurrentTelemetry);
            Assert.False(Directory.Exists(tempDiagnosticsDir));

            // Inject implausible 4.27 Hz + critical low battery state -> must be quarantined before ShutdownCoordinator/UI
            port.NextTelemetry = OutageLowTelemetry with { FrequencyHz = 4.27 };
            UpsTelemetry? quarantinedResult1 = await lifecycle.StepAsync();
            UpsTelemetry? quarantinedResult2 = await lifecycle.StepAsync();

            Assert.Same(healthy, quarantinedResult1);
            Assert.Same(healthy, quarantinedResult2);
            Assert.Same(healthy, lifecycle.CurrentTelemetry);
            Assert.Equal(0, shutdown.Calls);
        }
        finally
        {
            if (Directory.Exists(tempDiagnosticsDir))
            {
                Directory.Delete(tempDiagnosticsDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task OpenContextMenuFromTray_DispatchesOpenPauseResumeTestBeeperAndExitActions()
    {
        using var port = new MockUpsPort { NextTelemetry = LineNormalTelemetry };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        var exitDialog = new MockExitDialog { Result = ExitDialogResult.Cancel };
        var menu = new MutableContextMenu();

        using var lifecycle = new HostLifecycle(
            port,
            new FakeShutdownPort(),
            new FakeNotificationPort(),
            tray,
            popover,
            exitDialog,
            contextMenu: menu);

        await lifecycle.StepAsync();

        menu.MockMenuHandler = _ => ContextMenuAction.Open;
        lifecycle.OpenContextMenuFromTray();
        Assert.True(popover.IsVisible);

        menu.MockMenuHandler = _ => ContextMenuAction.ToggleUsbMonitoring;
        lifecycle.OpenContextMenuFromTray();
        Assert.True(lifecycle.IsPaused);
        lifecycle.OpenContextMenuFromTray();
        Assert.False(lifecycle.IsPaused);

        menu.MockMenuHandler = _ => ContextMenuAction.BatteryTest;
        lifecycle.OpenContextMenuFromTray();

        menu.MockMenuHandler = _ => ContextMenuAction.ToggleBeeper;
        lifecycle.OpenContextMenuFromTray();

        // Popover is currently visible (Dark); toggling theme updates it immediately to Light
        menu.MockMenuHandler = _ => ContextMenuAction.ToggleTheme;
        lifecycle.OpenContextMenuFromTray();
        Assert.Equal(UITheme.Light, popover.CurrentTheme);

        // Close popover, toggle theme back to Dark, and reopen to verify persisted override
        menu.MockMenuHandler = _ => ContextMenuAction.Open;
        lifecycle.OpenContextMenuFromTray();
        menu.MockMenuHandler = _ => ContextMenuAction.ToggleTheme;
        lifecycle.OpenContextMenuFromTray();
        menu.MockMenuHandler = _ => ContextMenuAction.Open;
        lifecycle.OpenContextMenuFromTray();
        Assert.Equal(UITheme.Dark, popover.CurrentTheme);

        bool exitRequested = false;
        lifecycle.ExitAction = () => exitRequested = true;
        exitDialog.Result = ExitDialogResult.Close;
        menu.MockMenuHandler = _ => ContextMenuAction.Exit;
        lifecycle.OpenContextMenuFromTray();
        Assert.True(exitRequested);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void TrayMonitorBootstrapper_ExplicitlyAppliesDryRunFlagPrecedence(bool isDryRunFlag, bool expectedDryRun)
    {
        var options = new TrayMonitorLaunchOptions(
            IsSimulation: isDryRunFlag,
            IsDryRun: isDryRunFlag,
            PollingIntervalMs: 1500);

        using var bootstrapper = new TrayMonitorBootstrapper(options, () => new MockUpsPort());

        Assert.Equal(expectedDryRun, bootstrapper.Lifecycle.ShutdownCoordinator.DryRun);
    }

    [Fact]
    public async Task HostLifecycle_WarningTickTimer_TicksCountdownToShutdownWithoutMoreTelemetry()
    {
        using var port = new MockUpsPort
        {
            NextTelemetry = TelemetryMother.CreateOnBattery(batteryPct: 15, runtimeMinutes: 15, batV: 22.0)
        };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        var shutdown = new FakeShutdownPort();
        using var lifecycle = new HostLifecycle(port, shutdown, new FakeNotificationPort(), tray, popover);
        lifecycle.ShutdownCoordinator.DryRun = false;
        lifecycle.ShutdownCoordinator.PreShutdownWarningSeconds = 2;

        var warningCompleted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lifecycle.ShutdownCoordinator.PreShutdownWarningChanged += state =>
        {
            if (!state.IsActive)
            {
                warningCompleted.TrySetResult(true);
            }
        };

        // 1st frame confirms outage start, 2nd & 3rd frames confirm 2 consecutive critical-battery readings
        await lifecycle.StepAsync();
        await lifecycle.StepAsync();
        await lifecycle.StepAsync();

        Assert.True(lifecycle.ShutdownCoordinator.IsWarningActive);
        Assert.Equal(0, shutdown.Calls);

        // No further StepAsync calls: 1s warning tick timer must drive countdown to completion
        Task completed = await Task.WhenAny(warningCompleted.Task, Task.Delay(TimeSpan.FromSeconds(6)));
        Assert.Same(warningCompleted.Task, completed);
        Assert.False(lifecycle.ShutdownCoordinator.IsWarningActive);
        Assert.Equal(1, shutdown.Calls);
    }

    [Fact]
    public async Task HostLifecycle_Stop_HaltsWarningTickTimerCleanly()
    {
        using var port = new MockUpsPort
        {
            NextTelemetry = TelemetryMother.CreateOnBattery(batteryPct: 15, runtimeMinutes: 15, batV: 22.0)
        };
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        var shutdown = new FakeShutdownPort();
        using var lifecycle = new HostLifecycle(port, shutdown, new FakeNotificationPort(), tray, popover);
        lifecycle.ShutdownCoordinator.DryRun = false;
        lifecycle.ShutdownCoordinator.PreShutdownWarningSeconds = 3;

        await lifecycle.StepAsync();
        await lifecycle.StepAsync();
        await lifecycle.StepAsync();

        Assert.True(lifecycle.ShutdownCoordinator.IsWarningActive);
        Assert.Equal(3, lifecycle.ShutdownCoordinator.WarningSecondsRemaining);

        int ticksAfterStop = 0;
        lifecycle.ShutdownCoordinator.PreShutdownWarningChanged += _ => Interlocked.Increment(ref ticksAfterStop);

        lifecycle.Stop();
        await Task.Delay(1400);

        Assert.Equal(0, ticksAfterStop);
        Assert.Equal(0, shutdown.Calls);
        Assert.Equal(3, lifecycle.ShutdownCoordinator.WarningSecondsRemaining);
    }

    [Fact]
    public void HostLifecycle_ContextMenuSettingsAction_RaisesSettingsRequested()
    {
        using var port = new MockUpsPort();
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        var menu = new StubContextMenu(ContextMenuAction.Settings);
        using var lifecycle = new HostLifecycle(
            port,
            null,
            null,
            tray,
            popover,
            contextMenu: menu);

        int requestedCount = 0;
        lifecycle.SettingsRequested += () => requestedCount++;

        tray.RaiseContextMenuRequested();

        Assert.Equal(1, requestedCount);
    }

    [Fact]
    public async Task HostLifecycle_AutoMuteOvernight_MutesAtNight_RespectsManualOverride_AndRestoresAtMorning()
    {
        using var port = new MockUpsPort();
        using var tray = new MockTrayIcon();
        using var popover = new MockPopover();
        using var lifecycle = new HostLifecycle(port, new FakeShutdownPort(), new FakeNotificationPort(), tray, popover)
        {
            AutoMuteOvernight = true
        };

        TimeSpan localOffset = DateTimeOffset.Now.Offset;
        var night2305 = new DateTimeOffset(2026, 12, 7, 23, 5, 0, localOffset);
        var night2315 = new DateTimeOffset(2026, 12, 7, 23, 15, 0, localOffset);
        var morning0705 = new DateTimeOffset(2026, 12, 8, 7, 5, 0, localOffset);

        port.NextTelemetry = LineNormalTelemetry with { IsBeeperMuted = false };
        await lifecycle.StepAsync(now: night2305);
        await Task.Delay(50);
        Assert.Equal(1, port.ToggleBeeperCalls);

        // Simulate user manually unmuting via popover during the same overnight window
        popover.RaiseToggleBeeperRequested();
        await Task.Delay(50);
        Assert.Equal(2, port.ToggleBeeperCalls);

        port.NextTelemetry = LineNormalTelemetry with { IsBeeperMuted = false };
        await lifecycle.StepAsync(now: night2315);
        await Task.Delay(50);
        Assert.Equal(2, port.ToggleBeeperCalls);

        // Next morning with muted telemetry: auto-restores alarm once
        port.NextTelemetry = LineNormalTelemetry with { IsBeeperMuted = true };
        await lifecycle.StepAsync(now: morning0705);
        await Task.Delay(50);
        Assert.Equal(3, port.ToggleBeeperCalls);
    }

    [Fact]
    public void TrayMonitorBootstrapper_AppliesPersistedSettings_AndRespectsCliPrecedence()
    {
        var store = new InMemoryUserSettingsStore(new UserSettings(
            SelectedModel: UpsModelPreset.ForzaNt2401Pro,
            IconMode: TrayIconMode.Short,
            ThemePreference: ThemePreference.Dark,
            PollingIntervalMs: 2500,
            AutoShutdownEnabled: false,
            CriticalBatteryPercent: 18,
            PreShutdownWarningSeconds: 30,
            StartWithWindows: false,
            AutoMuteOvernight: true));

        using var fromSettings = new TrayMonitorBootstrapper(
            new TrayMonitorLaunchOptions(IsSimulation: true, IsDryRun: false, PollingIntervalMs: ApplicationDefaults.DefaultPollingIntervalMs, HasExplicitInterval: false),
            () => new MockUpsPort(),
            store);

        Assert.True(fromSettings.Lifecycle.ShutdownCoordinator.DryRun);
        Assert.Equal(18, fromSettings.Lifecycle.ShutdownCoordinator.CriticalBatteryPercentThreshold);
        Assert.Equal(30, fromSettings.Lifecycle.ShutdownCoordinator.PreShutdownWarningSeconds);
        Assert.True(fromSettings.Lifecycle.AutoMuteOvernight);
        Assert.Equal(2500, fromSettings.EffectivePollingIntervalMs);

        var autoShutdownStore = new InMemoryUserSettingsStore(new UserSettings(
            PollingIntervalMs: 4000,
            AutoShutdownEnabled: true));

        using var cliOverrides = new TrayMonitorBootstrapper(
            new TrayMonitorLaunchOptions(IsSimulation: true, IsDryRun: true, PollingIntervalMs: 1200, HasExplicitInterval: true),
            () => new MockUpsPort(),
            autoShutdownStore);

        Assert.True(cliOverrides.Lifecycle.ShutdownCoordinator.DryRun);
        Assert.Equal(1200, cliOverrides.EffectivePollingIntervalMs);
    }

    [Fact]
    public async Task PopoverThemeToggle_AndRetryUsbScan_RouteToHostLifecycle()
    {
        var port = new MockUpsPort { IsConnected = false, NextTelemetry = LineNormalTelemetry };
        var tray = new MockTrayIcon();
        var popover = new MockPopover();
        ThemePreference? savedPreference = null;
        using var lifecycle = new HostLifecycle(
            port,
            new FakeShutdownPort(),
            new FakeNotificationPort(),
            tray,
            popover,
            new MockExitDialog(),
            new FakeScreenPlacementProvider(new ViewRect(0, 0, 1920, 1040), TaskbarEdge.Bottom),
            appThemeProvider: () => UITheme.Dark,
            initialThemePreference: ThemePreference.Dark,
            onThemePreferenceChanged: pref => savedPreference = pref);

        popover.RaiseThemeToggleRequested();
        Assert.Equal(ThemePreference.Light, savedPreference);

        popover.RaiseRetryUsbScanRequested();
        DateTime deadline = DateTime.UtcNow.AddSeconds(3);
        while (port.TryConnectCalls == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        Assert.True(port.TryConnectCalls >= 1);
        Assert.Equal(UpsOperationalState.LineNormal, lifecycle.OperationalState);
    }

    [Fact]
    public async Task NotificationActivated_RoutesRetryUsbAndOpenSettings_AndCriticalAlertViewTracksWarning()
    {
        var port = new MockUpsPort { IsConnected = false, NextTelemetry = LineNormalTelemetry };
        var tray = new MockTrayIcon();
        var popover = new MockPopover();
        var notificationPort = new FakeNotificationPort();
        var criticalAlert = new MockCriticalAlertView();
        int settingsRequested = 0;

        using var lifecycle = new HostLifecycle(
            port,
            new FakeShutdownPort(),
            notificationPort,
            tray,
            popover,
            new MockExitDialog(),
            new FakeScreenPlacementProvider(new ViewRect(0, 0, 1920, 1040), TaskbarEdge.Bottom),
            criticalAlertView: criticalAlert);

        lifecycle.SettingsRequested += () => settingsRequested++;

        notificationPort.RaiseActivated("open-settings");
        Assert.Equal(1, settingsRequested);

        notificationPort.RaiseActivated("retry-usb");
        DateTime deadline = DateTime.UtcNow.AddSeconds(3);
        while (port.TryConnectCalls == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }
        Assert.True(port.TryConnectCalls >= 1);

        lifecycle.ShutdownCoordinator.DryRun = false;
        lifecycle.ShutdownCoordinator.PreShutdownWarningSeconds = 30;
        UpsTelemetry criticalBattery = TelemetryMother.CreateOnBattery(batteryPct: 15, runtimeMinutes: 15, batV: 22.0);
        lifecycle.ShutdownCoordinator.Evaluate(criticalBattery);
        lifecycle.ShutdownCoordinator.Evaluate(criticalBattery);
        lifecycle.ShutdownCoordinator.Evaluate(criticalBattery);
        Assert.True(criticalAlert.IsVisible);
        Assert.NotNull(criticalAlert.LastContext);

        criticalAlert.RaisePostpone();
        Assert.True(lifecycle.ShutdownCoordinator.IsWarningPostponed);
        Assert.False(criticalAlert.IsVisible);
    }

    [Fact]
    public async Task PollOnceAsync_EmitsPowerOutageAndAcRestoredWithNotificationKind_WithoutDuplicates()
    {
        var port = new MockUpsPort { IsConnected = true, NextTelemetry = LineNormalTelemetry };
        var tray = new MockTrayIcon();
        var popover = new MockPopover();
        var notificationPort = new FakeNotificationPort();

        using var lifecycle = new HostLifecycle(
            port,
            new FakeShutdownPort(),
            notificationPort,
            tray,
            popover,
            new MockExitDialog(),
            new FakeScreenPlacementProvider(new ViewRect(0, 0, 1920, 1040), TaskbarEdge.Bottom));

        await lifecycle.StepAsync();
        Assert.Empty(notificationPort.Sent);

        port.NextTelemetry = TelemetryMother.CreateOnBattery(batteryPct: 80, runtimeMinutes: 20, batV: 24.5);
        await lifecycle.StepAsync();
        Assert.Single(notificationPort.Sent);
        Assert.Equal(NotificationKind.PowerOutage, notificationPort.Sent[0].Kind);

        port.NextTelemetry = LineNormalTelemetry;
        await lifecycle.StepAsync();
        Assert.Equal(2, notificationPort.Sent.Count);
        Assert.Equal(NotificationKind.AcRestored, notificationPort.Sent[1].Kind);
    }

    [Fact]
    public void TrayGracefulShutdown_WmClose_TriggersRequestExitAndDisconnectsPort()
    {
        var port = new MockUpsPort();
        var tray = new MockTrayIcon();
        var popover = new MockPopover();
        int exitCalls = 0;

        using var lifecycle = new HostLifecycle(
            port,
            new FakeShutdownPort(),
            new FakeNotificationPort(),
            tray,
            popover,
            new MockExitDialog(),
            new FakeScreenPlacementProvider(new ViewRect(0, 0, 1920, 1040), TaskbarEdge.Bottom));
        lifecycle.ExitAction = () => exitCalls++;

        tray.RaiseGracefulShutdownRequested();

        Assert.Equal(1, exitCalls);
        Assert.False(port.IsConnected);

        using var realRenderer = new TrayRenderer(showTrayIcon: false);
        int rendererShutdownCalls = 0;
        realRenderer.OnGracefulShutdownRequested += () => rendererShutdownCalls++;
        bool handled = realRenderer.HandleWindowMessage(0x0010, IntPtr.Zero, IntPtr.Zero);
        Assert.True(handled);
        Assert.Equal(1, rendererShutdownCalls);
    }

    private sealed class StubContextMenu(ContextMenuAction action) : IContextMenuView
    {
        public ContextMenuAction Show(ContextMenuState state, nint ownerHandle = 0) => action;
    }

    private sealed class MutableContextMenu : IContextMenuView
    {
        public Func<ContextMenuState, ContextMenuAction>? MockMenuHandler { get; set; }
        public ContextMenuAction Show(ContextMenuState state, nint ownerHandle = 0)
            => MockMenuHandler?.Invoke(state) ?? ContextMenuAction.None;
    }

    private sealed class InMemoryUserSettingsStore(UserSettings initial) : IUserSettingsStore
    {
        private UserSettings _settings = initial;

        public UserSettings Load() => _settings;
        public void Save(UserSettings settings) => _settings = settings;
        public UpsModelPreset? LoadSelectedModel() => _settings.SelectedModel;
        public void SaveSelectedModel(UpsModelPreset preset) => _settings = _settings with { SelectedModel = preset };
        public TrayIconMode? LoadIconMode() => _settings.IconMode;
        public void SaveIconMode(TrayIconMode mode) => _settings = _settings with { IconMode = mode };
        public ThemePreference LoadThemePreference() => _settings.ThemePreference;
        public void SaveThemePreference(ThemePreference preference) => _settings = _settings with { ThemePreference = preference };
    }
}
