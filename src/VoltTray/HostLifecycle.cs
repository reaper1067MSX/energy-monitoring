using VoltTray.UI.Tray;
using VoltTray.UI.Popover;
using VoltTray.Core.Telemetry;
using VoltTray.Core.History;
using VoltTray.Core.Safety;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Events;
using VoltTray.Hosting;
using VoltTray.Infrastructure.Diagnostics;
using VoltTray.Infrastructure.OS;
using VoltTray.Shared;
using VoltTray.Subscribers;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;

namespace VoltTray;

public sealed class HostLifecycle : IHostLifecycle
{
    private readonly IUpsDevicePort _upsPort;
    private readonly ShutdownCoordinator _shutdownCoordinator;
    private readonly ITrayIconView _trayRenderer;
    private readonly IPopoverView _popoverPainter;
    private readonly IExitDialogView _exitDialog;
    private readonly ICriticalAlertView? _criticalAlertView;
    private readonly INotificationPort _notificationPort;
    private readonly IScreenPlacementProvider _screenPlacementProvider;
    private readonly ITelemetryDiagnosticSink _telemetryProbe;
    private readonly IExecutionBoundary _executionBoundary;
    private readonly bool _delegateDiagnosticsToPort;
    private readonly SplitCockpitPresenter _presenter;
    private readonly IEventBus _eventBus;
    private readonly Func<UITheme>? _appThemeProvider;
    private readonly IContextMenuView? _contextMenu;
    private readonly Func<bool>? _isCompactIconModeProvider;
    private readonly Action? _toggleIconModeAction;
    private readonly Action<ThemePreference>? _onThemePreferenceChanged;
    private readonly ITelemetryHistoryTracker? _historyTracker;
    private readonly List<IDisposable> _subscriptions = new();
    private readonly object _warningTimerLock = new();
    private ThemePreference _themePreference;
    private CancellationTokenSource? _cts;
    private Task? _pollingTask;
    private Timer? _pauseTimer;
    private Timer? _warningTickTimer;
    private long _warningTimerGeneration;
    private bool _isDisposed;
    private bool _autoMutedOvernightActive;
    private bool _manualOvernightOverrideActive;
    private int _pollingIntervalMs = ApplicationDefaults.DefaultPollingIntervalMs;
    private DateTimeOffset? _lastEvaluatedTimestamp;
    private DateTimeOffset? _pausedUntil;
    private ViewRect? _lastAnchorRect;
    private int _consecutiveErrors;

    public UpsTelemetry? CurrentTelemetry => _presenter.CurrentTelemetry;
    public UpsOperationalState OperationalState { get; private set; } = UpsOperationalState.CommunicationsLost;
    public bool IsPaused => _pausedUntil.HasValue;
    public DateTimeOffset? PausedUntil => _pausedUntil;
    public bool AutoMuteOvernight { get; set; }
    public Action? ExitAction { get; set; }
    public event Action? SettingsRequested;
    public ITrayIconView TrayRenderer => _trayRenderer;
    public IPopoverView PopoverPainter => _popoverPainter;
    public ShutdownCoordinator ShutdownCoordinator => _shutdownCoordinator;
    public IUpsDevicePort UpsPort => _upsPort;
    public IEventBus EventBus => _eventBus;

    public HostLifecycle(
        IUpsDevicePort upsPort,
        ISafetyShutdownPort? shutdownPort = null,
        INotificationPort? notificationPort = null,
        ITrayIconView? trayRenderer = null,
        IPopoverView? popoverPainter = null,
        IExitDialogView? exitDialog = null,
        IScreenPlacementProvider? screenPlacementProvider = null,
        ITelemetryDiagnosticSink? telemetryProbe = null,
        IExecutionBoundary? executionBoundary = null,
        bool delegateDiagnosticsToPort = false,
        IEventBus? eventBus = null,
        Func<UITheme>? appThemeProvider = null,
        IContextMenuView? contextMenu = null,
        Func<bool>? isCompactIconModeProvider = null,
        Action? toggleIconModeAction = null,
        ThemePreference initialThemePreference = ThemePreference.Auto,
        Action<ThemePreference>? onThemePreferenceChanged = null,
        ITelemetryHistoryTracker? historyTracker = null,
        ICriticalAlertView? criticalAlertView = null)
    {
        _upsPort = upsPort ?? throw new ArgumentNullException(nameof(upsPort));
        _trayRenderer = trayRenderer ?? new TrayRenderer();
        _popoverPainter = popoverPainter ?? new NoOpPopoverView();
        _exitDialog = exitDialog ?? new NoOpExitDialogView();
        _criticalAlertView = criticalAlertView;
        _notificationPort = notificationPort ?? new WindowsNotificationPort();
        _screenPlacementProvider = screenPlacementProvider ?? new Win32ScreenPlacementProvider();
        _telemetryProbe = telemetryProbe ?? new InProcessTelemetryProbe();
        _executionBoundary = executionBoundary ?? new SafeExecutionMiddleware(_telemetryProbe);
        _delegateDiagnosticsToPort = delegateDiagnosticsToPort;
        _appThemeProvider = appThemeProvider;
        _contextMenu = contextMenu;
        _isCompactIconModeProvider = isCompactIconModeProvider;
        _toggleIconModeAction = toggleIconModeAction;
        _themePreference = initialThemePreference;
        _onThemePreferenceChanged = onThemePreferenceChanged;
        _historyTracker = historyTracker;
        _shutdownCoordinator = new ShutdownCoordinator(
            shutdownPort ?? new WindowsShutdownPort(),
            _notificationPort);
        _presenter = new SplitCockpitPresenter(
            _trayRenderer,
            _popoverPainter,
            () => _upsPort.ToggleBeeperAsync(),
            () => _upsPort.TriggerSelfTestAsync());

        _eventBus = eventBus ?? new InProcessEventBus(_executionBoundary);
        _subscriptions.Add(new ShutdownSubscriber(_eventBus, _shutdownCoordinator));
        _subscriptions.Add(new TrayStatusSubscriber(_eventBus, _trayRenderer, _presenter));
        _subscriptions.Add(_eventBus.Subscribe<TelemetryReceived>(RefreshVisiblePopover));

        _popoverPainter.OnSelfTestRequested += HandleSelfTestRequested;
        _popoverPainter.OnToggleBeeperRequested += HandleToggleBeeperRequested;
        _popoverPainter.OnResumeMonitoringRequested += Resume;
        _popoverPainter.OnSettingsRequested += HandleSettingsRequested;
        _popoverPainter.OnThemeToggleRequested += HandleThemeToggleRequested;
        _popoverPainter.OnRetryUsbScanRequested += HandleRetryUsbScanRequested;
        _trayRenderer.OnTrayIconClicked += HandleTrayIconClicked;
        _trayRenderer.OnContextMenuRequested += HandleContextMenuRequested;
        _trayRenderer.OnSystemThemeOrPowerChanged += HandleSystemThemeOrPowerChanged;
        _trayRenderer.OnGracefulShutdownRequested += RequestExit;
        _shutdownCoordinator.PreShutdownWarningChanged += HandlePreShutdownWarningChanged;
        _notificationPort.NotificationActivated += HandleNotificationActivated;
        if (_criticalAlertView != null)
        {
            _criticalAlertView.OnPostponeRequested += HandlePostponeWarningRequested;
            _criticalAlertView.OnShutdownNowRequested += HandleCommitShutdownNowRequested;
        }
    }

    public HostLifecycle(IUpsDevicePort port, ITrayIconView tray, IPopoverView popover)
        : this(port, null, null, tray, popover)
    {
    }

    public void Start(int intervalMs = ApplicationDefaults.DefaultPollingIntervalMs)
    {
        if (_pollingTask != null)
        {
            return;
        }

        _eventBus.Publish(new MonitoringStatusChanged(OperationalState));

        if (_shutdownCoordinator.IsWarningActive)
        {
            HandlePreShutdownWarningChanged(new PreShutdownWarningState(
                IsActive: true,
                SecondsRemaining: _shutdownCoordinator.WarningSecondsRemaining,
                TotalSeconds: _shutdownCoordinator.PreShutdownWarningSeconds,
                Reason: string.Empty));
        }

        _pollingIntervalMs = Math.Clamp(intervalMs, HostConstants.MinimumPollingIntervalMs, HostConstants.MaximumPollingIntervalMs);
        int effectiveIntervalMs = _pollingIntervalMs;
        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        _pollingTask = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(effectiveIntervalMs));
            int reconnectBackoffMs = 0;

            while (!token.IsCancellationRequested)
            {
                try
                {
                    Result<UpsTelemetry?> loopResult = await _executionBoundary
                        .ExecuteAsync(ct => PollOnceAsync(ct), "HostLifecycle.PollLoop", token)
                        .ConfigureAwait(false);

                    bool isHealthySample = loopResult.IsSuccess && loopResult.Value != null && _consecutiveErrors == 0;
                    if (isHealthySample)
                    {
                        reconnectBackoffMs = 0;
                        await timer.WaitForNextTickAsync(token).ConfigureAwait(false);
                        continue;
                    }

                    reconnectBackoffMs = ComputeNextReconnectBackoffMs(effectiveIntervalMs, reconnectBackoffMs);
                    await Task.Delay(reconnectBackoffMs, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }, token);
    }

    public async Task<UpsTelemetry?> PollOnceAsync(CancellationToken token = default, DateTimeOffset? now = null)
    {
        DateTimeOffset timestamp = now ?? DateTimeOffset.UtcNow;
        if (_pausedUntil.HasValue)
        {
            if (timestamp >= _pausedUntil.Value)
            {
                Resume();
            }
            else
            {
                OperationalState = UpsOperationalState.Paused;
                _eventBus.Publish(new MonitoringStatusChanged(UpsOperationalState.Paused));
                return CurrentTelemetry;
            }
        }

        Result<UpsTelemetry?> pollResult = await _executionBoundary
            .ExecuteAsync(ct => _upsPort.ReadTelemetryAsync(timestamp, ct), "HostLifecycle.ReadTelemetry", token)
            .ConfigureAwait(false);
        UpsTelemetry? telemetry = pollResult.IsSuccess ? pollResult.Value : null;

        if (telemetry == null)
        {
            _consecutiveErrors++;
            if (_consecutiveErrors >= HostConstants.ConsecutiveErrorsBeforeCommLost || CurrentTelemetry == null)
            {
                bool transitionedToLost = OperationalState != UpsOperationalState.CommunicationsLost
                    && CurrentTelemetry != null;
                OperationalState = UpsOperationalState.CommunicationsLost;
                _eventBus.Publish(new MonitoringStatusChanged(UpsOperationalState.CommunicationsLost));
                if (transitionedToLost)
                {
                    bool isSpanish = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
                        .Equals(LocalizationConstants.SpanishCulturePrefix, StringComparison.OrdinalIgnoreCase);
                    _notificationPort.ShowNotification(
                        isSpanish ? LocalizationConstants.ToastConnectionLostTitleEs : LocalizationConstants.ToastConnectionLostTitleEn,
                        isSpanish ? LocalizationConstants.ToastConnectionLostBodyEs : LocalizationConstants.ToastConnectionLostBodyEn,
                        NotificationSeverity.Warning,
                        NotificationKind.ConnectionLost);
                }
            }

            return CurrentTelemetry;
        }

        if (!_delegateDiagnosticsToPort)
        {
            TelemetryAnomalyKind? physicsAnomaly = TelemetryPlausibilityGuard.EvaluatePhysics(telemetry, CurrentTelemetry);
            if (physicsAnomaly != null)
            {
                _telemetryProbe.Record(
                    ReadOnlySpan<byte>.Empty,
                    telemetry,
                    physicsAnomaly,
                    "Quarantined in HostLifecycle.PollOnceAsync");
                _telemetryProbe.DumpRecent();
                return CurrentTelemetry;
            }

            _telemetryProbe.Record(ReadOnlySpan<byte>.Empty, telemetry);
        }
        _consecutiveErrors = 0;
        UpsOperationalState previousState = OperationalState;
        bool hadShutdownInitiated = _shutdownCoordinator.IsShutdownInitiated;
        OperationalState = telemetry.State;
        _eventBus.Publish(new TelemetryReceived(telemetry, timestamp));
        NotifyPowerTransition(previousState, telemetry, hadShutdownInitiated);
        EvaluateOvernightAutoMute(telemetry, timestamp);

        return telemetry;
    }

    public void UpdatePollingInterval(int intervalMs)
    {
        int clamped = Math.Clamp(intervalMs, HostConstants.MinimumPollingIntervalMs, HostConstants.MaximumPollingIntervalMs);
        _pollingIntervalMs = clamped;
        if (_pollingTask == null || Volatile.Read(ref _isDisposed))
        {
            return;
        }

        StopPollingLoopOnly();
        Start(clamped);
    }

    public void ApplyThemePreference(ThemePreference preference)
    {
        _themePreference = preference;
        _onThemePreferenceChanged?.Invoke(preference);
        if (_popoverPainter.IsVisible)
        {
            UpsTelemetry themeTelemetry = CurrentTelemetry ?? UpsTelemetry.CreateDefault() with { State = OperationalState };
            if (IsPaused)
            {
                themeTelemetry = themeTelemetry with { State = UpsOperationalState.Paused };
            }

            (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = ResolvePlacement();
            ShowPopover(themeTelemetry, ResolveAppTheme(), anchorRect, edge, workArea, _historyTracker?.GetSnapshot());
        }
    }

    private void RefreshVisiblePopover(TelemetryReceived received)
    {
        TelemetryHistorySnapshot? snapshot = _historyTracker?.RecordSample(received.Telemetry);
        if (!_popoverPainter.IsVisible)
        {
            return;
        }

        UpsTelemetry displayTelemetry = IsPaused
            ? received.Telemetry with { State = UpsOperationalState.Paused }
            : received.Telemetry;
        (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = ResolvePlacement();
        ShowPopover(displayTelemetry, ResolveAppTheme(), anchorRect, edge, workArea, snapshot);
    }

    public Task<UpsTelemetry?> StepAsync(CancellationToken token = default, DateTimeOffset? now = null)
    {
        return PollOnceAsync(token, now);
    }

    public void Pause(TimeSpan? duration = null, DateTimeOffset? now = null)
    {
        TimeSpan span = duration ?? TimeSpan.FromMinutes(ApplicationDefaults.DefaultPauseMinutes);
        _pausedUntil = (now ?? DateTimeOffset.UtcNow) + span;
        OperationalState = UpsOperationalState.Paused;
        _upsPort.Disconnect();
        _eventBus.Publish(new MonitoringStatusChanged(UpsOperationalState.Paused));
        if (_popoverPainter.IsVisible)
        {
            (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = ResolvePlacement();
            UpsTelemetry pausedSnapshot = (CurrentTelemetry ?? UpsTelemetry.CreateDefault()) with { State = UpsOperationalState.Paused };
            ShowPopover(pausedSnapshot, ResolveAppTheme(), anchorRect, edge, workArea, _historyTracker?.GetSnapshot());
        }
        _pauseTimer?.Dispose();
        int timerDueMs = (int)Math.Min(Math.Max(HostConstants.MinimumPauseTimerMs, span.TotalMilliseconds), int.MaxValue);
        _pauseTimer = new Timer(_ => Resume(), null, timerDueMs, Timeout.Infinite);
    }

    public void PauseMonitoring(TimeSpan? duration = null)
    {
        Pause(duration);
    }

    public void Resume()
    {
        _pauseTimer?.Dispose();
        _pauseTimer = null;
        _pausedUntil = null;
        _upsPort.TryConnect();
        if (_popoverPainter.IsVisible)
        {
            (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = ResolvePlacement();
            UpsTelemetry resumedTelemetry = CurrentTelemetry ?? UpsTelemetry.CreateDefault();
            ShowPopover(resumedTelemetry, ResolveAppTheme(), anchorRect, edge, workArea, _historyTracker?.GetSnapshot(), pausedMinutesOverride: null);
        }
    }

    public void ResumeMonitoring()
    {
        Resume();
    }

    public ExitDialogResult ShowExitDialog(UITheme theme = UITheme.Dark, nint ownerHandle = 0)
    {
        string upsStateSummary = BuildExitStateSummary();
        ExitDialogResult result = _exitDialog.Show(theme, ownerHandle, upsStateSummary);
        if (result == ExitDialogResult.Pause)
        {
            Pause();
        }
        else if (result == ExitDialogResult.Close)
        {
            RequestExit();
        }

        return result;
    }

    private string BuildExitStateSummary()
    {
        if (IsPaused)
        {
            return UpsOperationalState.Paused.ToString();
        }

        if (CurrentTelemetry is not { } telemetry)
        {
            return OperationalState.ToString();
        }

        return telemetry.EstimatedRuntimeMinutes is > 0
            ? FormattableString.Invariant($"{telemetry.State} · {telemetry.BatteryPercentage}% (≈ {telemetry.EstimatedRuntimeMinutes} min)")
            : FormattableString.Invariant($"{telemetry.State} · {telemetry.BatteryPercentage}%");
    }

    public void RequestExit()
    {
        Stop();
        ExitAction?.Invoke();
    }

    public void Stop()
    {
        StopPollingLoopOnly();
        _pauseTimer?.Dispose();
        _pauseTimer = null;
        lock (_warningTimerLock)
        {
            _warningTimerGeneration++;
            _warningTickTimer?.Dispose();
            _warningTickTimer = null;
        }
        _historyTracker?.Flush();
        _upsPort.Disconnect();
    }

    private void StopPollingLoopOnly()
    {
        _cts?.Cancel();
        try
        {
            _pollingTask?.Wait(HostConstants.PollingStopTimeoutMs);
        }
        catch (OperationCanceledException)
        {
        }
        catch (AggregateException aggregateException) when (
            aggregateException.InnerExceptions.All(ex => ex is OperationCanceledException))
        {
        }

        _pollingTask = null;
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose()
    {
        lock (_warningTimerLock)
        {
            Volatile.Write(ref _isDisposed, true);
            _warningTimerGeneration++;
            _warningTickTimer?.Dispose();
            _warningTickTimer = null;
        }

        _shutdownCoordinator.PreShutdownWarningChanged -= HandlePreShutdownWarningChanged;
        _notificationPort.NotificationActivated -= HandleNotificationActivated;
        if (_criticalAlertView != null)
        {
            _criticalAlertView.OnPostponeRequested -= HandlePostponeWarningRequested;
            _criticalAlertView.OnShutdownNowRequested -= HandleCommitShutdownNowRequested;
        }
        _popoverPainter.OnSelfTestRequested -= HandleSelfTestRequested;
        _popoverPainter.OnToggleBeeperRequested -= HandleToggleBeeperRequested;
        _popoverPainter.OnResumeMonitoringRequested -= Resume;
        _popoverPainter.OnSettingsRequested -= HandleSettingsRequested;
        _popoverPainter.OnThemeToggleRequested -= HandleThemeToggleRequested;
        _popoverPainter.OnRetryUsbScanRequested -= HandleRetryUsbScanRequested;
        _trayRenderer.OnTrayIconClicked -= HandleTrayIconClicked;
        _trayRenderer.OnContextMenuRequested -= HandleContextMenuRequested;
        _trayRenderer.OnSystemThemeOrPowerChanged -= HandleSystemThemeOrPowerChanged;
        _trayRenderer.OnGracefulShutdownRequested -= RequestExit;

        Stop();
        foreach (IDisposable subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _trayRenderer.Dispose();
        _popoverPainter.Dispose();
        _criticalAlertView?.Dispose();
        _upsPort.Dispose();
    }

    public void TogglePopoverFromTray(ViewRect? anchorOverride = null) => HandleTrayIconClicked(anchorOverride);

    public void OpenContextMenuFromTray() => HandleContextMenuRequested();

    private void HandleSystemThemeOrPowerChanged()
    {
        _eventBus.Publish(new MonitoringStatusChanged(OperationalState));
        if (!_popoverPainter.IsVisible)
        {
            return;
        }

        (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = ResolvePlacement();
        UpsTelemetry displayTelemetry = CurrentTelemetry ?? UpsTelemetry.CreateDefault();
        if (IsPaused)
        {
            displayTelemetry = displayTelemetry with { State = UpsOperationalState.Paused };
        }
        else if (CurrentTelemetry == null)
        {
            displayTelemetry = displayTelemetry with { State = OperationalState };
        }

        ShowPopover(
            displayTelemetry,
            ResolveAppTheme(),
            anchorRect,
            edge,
            workArea,
            _historyTracker?.GetSnapshot());
    }

    private void HandlePreShutdownWarningChanged(PreShutdownWarningState state)
    {
        if (state.IsActive && _shutdownCoordinator.IsWarningActive && !Volatile.Read(ref _isDisposed))
        {
            _criticalAlertView?.UpdateWarning(new CriticalAlertContext(
                state,
                ResolveAppTheme(),
                CurrentTelemetry?.InputVoltageAc ?? 0.0,
                CurrentTelemetry?.BatteryPercentage ?? 0,
                CurrentTelemetry?.LoadPercentage ?? 0,
                CurrentTelemetry?.ActiveLoadWatts ?? 0,
                IsDryRun: _shutdownCoordinator.DryRun));
        }
        else
        {
            _criticalAlertView?.Dismiss();
        }

        lock (_warningTimerLock)
        {
            if (state.IsActive && _shutdownCoordinator.IsWarningActive && !Volatile.Read(ref _isDisposed))
            {
                if (_warningTickTimer == null)
                {
                    long generation = _warningTimerGeneration;
                    _warningTickTimer = new Timer(
                        HandleWarningTick,
                        generation,
                        SafetyConstants.WarningTickIntervalMs,
                        SafetyConstants.WarningTickIntervalMs);
                }
                return;
            }

            _warningTimerGeneration++;
            _warningTickTimer?.Dispose();
            _warningTickTimer = null;
        }
    }

    private void NotifyPowerTransition(
        UpsOperationalState previousState,
        UpsTelemetry telemetry,
        bool hadShutdownInitiated)
    {
        bool isSpanish = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            .Equals(LocalizationConstants.SpanishCulturePrefix, StringComparison.OrdinalIgnoreCase);

        if (previousState is UpsOperationalState.LineNormal or UpsOperationalState.ChargingAvr &&
            telemetry.State == UpsOperationalState.OnBattery)
        {
            string title = isSpanish ? LocalizationConstants.ToastOutageTitleEs : LocalizationConstants.ToastOutageTitleEn;
            string bodyTemplate = isSpanish ? LocalizationConstants.ToastOutageBodyEs : LocalizationConstants.ToastOutageBodyEn;
            string minutesText = telemetry.EstimatedRuntimeMinutes is > 0
                ? telemetry.EstimatedRuntimeMinutes.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : LocalizationConstants.UnavailablePlaceholder;
            string body = bodyTemplate
                .Replace("{battery}", telemetry.BatteryPercentage.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{minutes}", minutesText, StringComparison.Ordinal);
            _notificationPort.ShowNotification(title, body, NotificationSeverity.Warning, NotificationKind.PowerOutage);
        }
        else if (previousState is UpsOperationalState.OnBattery or UpsOperationalState.BatteryLow &&
                 telemetry.State is UpsOperationalState.LineNormal or UpsOperationalState.ChargingAvr &&
                 !hadShutdownInitiated)
        {
            _notificationPort.ShowNotification(
                isSpanish ? LocalizationConstants.ToastRestoreTitleEs : LocalizationConstants.ToastRestoreTitleEn,
                isSpanish ? LocalizationConstants.ToastRestoreBodyEs : LocalizationConstants.ToastRestoreBodyEn,
                NotificationSeverity.Info,
                NotificationKind.AcRestored);
        }
    }

    private void HandlePostponeWarningRequested()
    {
        _shutdownCoordinator.PostponeWarning();
    }

    private void HandleCommitShutdownNowRequested()
    {
        _shutdownCoordinator.CommitShutdownNow();
    }

    private void HandleNotificationActivated(string argument)
    {
        switch (argument)
        {
            case HostConstants.ToastArgOpenPopover:
            case HostConstants.ToastArgOpenOutages:
                TogglePopoverFromTray();
                break;
            case HostConstants.ToastArgMuteAlarm:
                HandleToggleBeeperRequested();
                break;
            case HostConstants.ToastArgRetryUsb:
                HandleRetryUsbScanRequested();
                break;
            case HostConstants.ToastArgOpenSettings:
                HandleSettingsRequested();
                break;
        }
    }

    private void HandleWarningTick(object? state)
    {
        long callbackGeneration = state is long g ? g : -1;
        lock (_warningTimerLock)
        {
            if (Volatile.Read(ref _isDisposed) ||
                callbackGeneration != _warningTimerGeneration ||
                _warningTickTimer == null)
            {
                return;
            }
        }

        if (!_shutdownCoordinator.IsWarningActive)
        {
            return;
        }

        _executionBoundary.Execute(
            () => _shutdownCoordinator.TickWarning(),
            nameof(ShutdownCoordinator.TickWarning));
    }

    private void HandleSelfTestRequested()
    {
        RunCommandInBackground(_presenter.TriggerSelfTestAsync, HostConstants.TriggerSelfTestOperation);
    }

    private void HandleToggleBeeperRequested()
    {
        DateTimeOffset referenceTime = _lastEvaluatedTimestamp ?? DateTimeOffset.Now;
        if (AutoMuteOvernight && IsWithinOvernightWindow(referenceTime.ToLocalTime()))
        {
            _manualOvernightOverrideActive = true;
        }

        RunCommandInBackground(_presenter.ToggleBeeperAsync, HostConstants.ToggleBeeperOperation);
    }

    private void HandleSettingsRequested()
    {
        SettingsRequested?.Invoke();
    }

    private void HandleThemeToggleRequested()
    {
        UITheme windowsDefault = _appThemeProvider?.Invoke() ?? UITheme.Light;
        UITheme targetTheme = ResolveAppTheme() == UITheme.Dark ? UITheme.Light : UITheme.Dark;
        _themePreference = targetTheme == windowsDefault
            ? ThemePreference.Auto
            : (targetTheme == UITheme.Dark ? ThemePreference.Dark : ThemePreference.Light);
        _onThemePreferenceChanged?.Invoke(_themePreference);
        if (_popoverPainter.IsVisible)
        {
            UpsTelemetry themeTelemetry = CurrentTelemetry ?? UpsTelemetry.CreateDefault() with { State = OperationalState };
            if (IsPaused)
            {
                themeTelemetry = themeTelemetry with { State = UpsOperationalState.Paused };
            }

            (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = ResolvePlacement();
            ShowPopover(themeTelemetry, targetTheme, anchorRect, edge, workArea, _historyTracker?.GetSnapshot());
        }
    }

    private void HandleRetryUsbScanRequested()
    {
        _ = _executionBoundary.ExecuteAsync(async ct =>
        {
            await _upsPort.ConnectAsync(cancellationToken: ct).ConfigureAwait(false);
            return await PollOnceAsync(ct).ConfigureAwait(false);
        }, HostConstants.RetryUsbScanOperation);
    }

    private void EvaluateOvernightAutoMute(UpsTelemetry telemetry, DateTimeOffset timestamp)
    {
        _lastEvaluatedTimestamp = timestamp;
        if (!AutoMuteOvernight || IsPaused)
        {
            return;
        }

        bool isOvernight = IsWithinOvernightWindow(timestamp.ToLocalTime());
        if (isOvernight)
        {
            if (!_manualOvernightOverrideActive && !telemetry.IsBeeperMuted && !_autoMutedOvernightActive)
            {
                _autoMutedOvernightActive = true;
                RunCommandInBackground(_presenter.ToggleBeeperAsync, HostConstants.ToggleBeeperOperation);
            }

            return;
        }

        _manualOvernightOverrideActive = false;
        if (_autoMutedOvernightActive)
        {
            _autoMutedOvernightActive = false;
            if (telemetry.IsBeeperMuted)
            {
                RunCommandInBackground(_presenter.ToggleBeeperAsync, HostConstants.ToggleBeeperOperation);
            }
        }
    }

    private static bool IsWithinOvernightWindow(DateTimeOffset localTime)
        => localTime.Hour >= HostConstants.OvernightMuteStartHour
            || localTime.Hour < HostConstants.OvernightMuteEndHour;

    private void RunCommandInBackground(Func<Task<bool>> command, string operationName)
    {
        _ = _executionBoundary.ExecuteAsync(_ => command(), operationName);
    }

    private void HandleContextMenuRequested()
    {
        if (_contextMenu == null)
        {
            ShowExitDialog(ResolveAppTheme());
            return;
        }

        string? modelName = CurrentTelemetry?.BankSpec.Label ?? ApplicationDefaults.DefaultUpsDisplayName;
        string statusSummary = IsPaused
            ? UpsOperationalState.Paused.ToString()
            : (CurrentTelemetry is { } telemetry
                ? FormattableString.Invariant($"{telemetry.State} · {telemetry.BatteryPercentage}%")
                : OperationalState.ToString());

        var state = new ContextMenuState(
            IsPaused,
            CurrentTelemetry?.IsBeeperMuted ?? false,
            CurrentTelemetry?.IsTestInProgress ?? false,
            ResolveAppTheme() == UITheme.Dark,
            _isCompactIconModeProvider?.Invoke() ?? false,
            modelName,
            statusSummary);

        _contextMenu.ShowAsync(state, ApplyContextMenuAction, _trayRenderer.WindowHandle);
    }

    private void ApplyContextMenuAction(ContextMenuAction action)
    {
        switch (action)
        {
            case ContextMenuAction.Open:
                TogglePopoverFromTray();
                break;
            case ContextMenuAction.ToggleUsbMonitoring:
                if (IsPaused)
                {
                    Resume();
                }
                else
                {
                    Pause();
                }
                break;
            case ContextMenuAction.BatteryTest:
                HandleSelfTestRequested();
                break;
            case ContextMenuAction.ToggleBeeper:
                HandleToggleBeeperRequested();
                break;
            case ContextMenuAction.ToggleTheme:
                HandleThemeToggleRequested();
                break;
            case ContextMenuAction.ToggleIconMode:
                _toggleIconModeAction?.Invoke();
                break;
            case ContextMenuAction.Settings:
                HandleSettingsRequested();
                break;
            case ContextMenuAction.Exit:
                ShowExitDialog(ResolveAppTheme());
                break;
        }
    }

    private UITheme ResolveAppTheme() => _themePreference switch
    {
        ThemePreference.Dark => UITheme.Dark,
        ThemePreference.Light => UITheme.Light,
        _ => _appThemeProvider?.Invoke() ?? _popoverPainter.CurrentTheme
    };

    private void HandleTrayIconClicked() => HandleTrayIconClicked(anchorOverride: null);

    private void HandleTrayIconClicked(ViewRect? anchorOverride)
    {
        (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = ResolvePlacement(anchorOverride);
        _lastAnchorRect = anchorRect;
        UITheme theme = ResolveAppTheme();
        int? pausedMinutes = ComputePausedMinutesRemaining();
        bool isDryRun = _shutdownCoordinator.DryRun;

        if (CurrentTelemetry != null && !IsPaused)
        {
            _presenter.TogglePopover(
                anchorRect,
                edge,
                workArea,
                theme,
                _historyTracker?.GetSnapshot(),
                isDryRun,
                pausedMinutes,
                _shutdownCoordinator.CriticalBatteryPercentThreshold);
            return;
        }

        if (_popoverPainter.IsVisible)
        {
            _popoverPainter.Hide();
            return;
        }

        UpsTelemetry displayTelemetry = CurrentTelemetry ?? UpsTelemetry.CreateDefault();
        if (IsPaused)
        {
            displayTelemetry = displayTelemetry with { State = UpsOperationalState.Paused };
        }
        else if (CurrentTelemetry == null)
        {
            displayTelemetry = displayTelemetry with { State = OperationalState };
        }

        ShowPopover(displayTelemetry, theme, anchorRect, edge, workArea, _historyTracker?.GetSnapshot(), pausedMinutes);
    }

    private void ShowPopover(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect anchorRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history)
        => ShowPopover(telemetry, theme, anchorRect, edge, workArea, history, ComputePausedMinutesRemaining());

    private void ShowPopover(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect anchorRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history,
        int? pausedMinutesOverride)
    {
        _popoverPainter.Show(
            telemetry,
            theme,
            anchorRect,
            edge,
            workArea,
            history,
            _shutdownCoordinator.DryRun,
            pausedMinutesOverride,
            _shutdownCoordinator.CriticalBatteryPercentThreshold);
    }

    private int? ComputePausedMinutesRemaining()
    {
        if (!_pausedUntil.HasValue)
        {
            return null;
        }

        return Math.Max(1, (int)Math.Ceiling((_pausedUntil.Value - DateTimeOffset.UtcNow).TotalMinutes));
    }

    private (ViewRect AnchorRect, ViewRect WorkArea, TaskbarEdge Edge) ResolvePlacement(ViewRect? anchorOverride = null)
    {
        ViewRect? liveIconRect = anchorOverride ?? _trayRenderer.TryGetIconRect() ?? _lastAnchorRect;
        if (liveIconRect is ViewRect resolvedIconRect)
        {
            (ViewRect workArea, TaskbarEdge edge) = _screenPlacementProvider.GetWorkAreaForAnchor(resolvedIconRect);
            return (resolvedIconRect, workArea, edge);
        }

        (ViewRect fallbackWorkArea, TaskbarEdge fallbackEdge) = _screenPlacementProvider.GetWorkAreaForAnchor(default);
        int anchorLeft = fallbackEdge == TaskbarEdge.Left
            ? fallbackWorkArea.Left
            : Math.Max(fallbackWorkArea.Left, fallbackWorkArea.Right - HostConstants.FallbackAnchorOffsetPx);
        int anchorTop = fallbackEdge == TaskbarEdge.Top
            ? fallbackWorkArea.Top
            : Math.Max(fallbackWorkArea.Top, fallbackWorkArea.Bottom - HostConstants.FallbackAnchorSizePx);
        var fallbackAnchor = new ViewRect(
            anchorLeft,
            anchorTop,
            anchorLeft + HostConstants.FallbackAnchorSizePx,
            anchorTop + HostConstants.FallbackAnchorSizePx);

        return (fallbackAnchor, fallbackWorkArea, fallbackEdge);
    }

    private static int ComputeNextReconnectBackoffMs(int baseIntervalMs, int currentBackoffMs)
    {
        int initialDelayMs = Math.Max(HostConstants.MinimumPauseTimerMs, baseIntervalMs);
        if (currentBackoffMs <= 0)
        {
            return initialDelayMs;
        }

        int maxBackoffMs = Math.Max(initialDelayMs, HostConstants.MaxReconnectBackoffMs);
        return Math.Min(currentBackoffMs * HostConstants.BackoffMultiplier, maxBackoffMs);
    }
}
