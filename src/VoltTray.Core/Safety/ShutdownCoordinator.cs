using VoltTray.Core.Telemetry;
using System;

namespace VoltTray.Core.Safety;

public sealed class ShutdownCoordinator
{
    private static readonly IReadOnlyList<IShutdownTriggerRule> DefaultTriggerRules =
    [
        new ImmediateHardwareLowTriggerRule(),
        new CriticalBatteryPercentRule(),
        new RuntimeThresholdTriggerRule(),
        new UnconfiguredBlockVoltageTriggerRule()
    ];

    private readonly object _syncLock = new();
    private readonly ISafetyShutdownPort _shutdownPort;
    private readonly INotificationPort _notificationPort;
    private readonly IReadOnlyList<IShutdownTriggerRule> _triggerRules;
    private readonly SelfTestImmunityTracker _selfTestImmunityTracker = new();
    private readonly Queue<PreShutdownWarningState> _pendingWarningEvents = new();
    private bool _isDispatchingWarningEvents;

    private bool _dryRun = true;
    private int _runtimeThresholdMinutes = SafetyConstants.DefaultRuntimeThresholdMinutes;
    private int? _criticalBatteryPercentThreshold = SafetyConstants.DefaultCriticalBatteryPercent;
    private int _preShutdownWarningSeconds = SafetyConstants.DefaultPreShutdownWarningSeconds;

    private int _outageCycleCount;
    private int _lowRuntimeCycleCount;
    private bool _shutdownInitiated;

    private bool _isWarningActive;
    private bool _isWarningPostponed;
    private int _warningSecondsRemaining;
    private int _warningTotalSeconds;
    private DateTimeOffset? _warningStartedAtUtc;
    private string _warningReason = string.Empty;
    private DateTimeOffset? _postponeExpiresAt;

    public bool DryRun
    {
        get { lock (_syncLock) return _dryRun; }
        set { lock (_syncLock) _dryRun = value; }
    }

    public int RuntimeThresholdMinutes
    {
        get { lock (_syncLock) return _runtimeThresholdMinutes; }
        set { lock (_syncLock) _runtimeThresholdMinutes = value; }
    }

    public int? CriticalBatteryPercentThreshold
    {
        get { lock (_syncLock) return _criticalBatteryPercentThreshold; }
        set { lock (_syncLock) _criticalBatteryPercentThreshold = value; }
    }

    public int PreShutdownWarningSeconds
    {
        get { lock (_syncLock) return _preShutdownWarningSeconds; }
        set { lock (_syncLock) _preShutdownWarningSeconds = Math.Max(0, value); }
    }

    public bool IsShutdownInitiated { get { lock (_syncLock) return _shutdownInitiated; } }
    public int OutageCycleCount { get { lock (_syncLock) return _outageCycleCount; } }
    public int LowRuntimeCycleCount { get { lock (_syncLock) return _lowRuntimeCycleCount; } }
    public bool IsWarningActive { get { lock (_syncLock) return _isWarningActive; } }
    public bool IsWarningPostponed { get { lock (_syncLock) return _isWarningPostponed; } }
    public int WarningSecondsRemaining { get { lock (_syncLock) return _warningSecondsRemaining; } }
    public DateTimeOffset? PostponeExpiresAt { get { lock (_syncLock) return _postponeExpiresAt; } }

    public event Action<PreShutdownWarningState>? PreShutdownWarningChanged;

    public ShutdownCoordinator(
        ISafetyShutdownPort shutdownPort,
        INotificationPort notificationPort,
        IReadOnlyList<IShutdownTriggerRule>? rules = null)
    {
        _shutdownPort = shutdownPort ?? throw new ArgumentNullException(nameof(shutdownPort));
        _notificationPort = notificationPort ?? throw new ArgumentNullException(nameof(notificationPort));
        _triggerRules = rules ?? DefaultTriggerRules;
    }

    public void Evaluate(UpsTelemetry telemetry, DateTimeOffset? now = null)
    {
        if (telemetry == null)
        {
            return;
        }

        bool onBattery = telemetry.PowerStatus is { } status
            ? status.IsOnBattery
            : telemetry.State is UpsOperationalState.OnBattery or UpsOperationalState.BatteryLow;

        bool lowBattery = telemetry.PowerStatus is { } powerStatus
            ? powerStatus.IsBatteryLow
            : telemetry.State == UpsOperationalState.BatteryLow;

        bool isTestInProgress = telemetry.IsTestInProgress || (telemetry.PowerStatus?.IsSelfTestActive ?? false);

        Evaluate(
            onBattery,
            lowBattery,
            telemetry.EstimatedRuntimeMinutes,
            isTestInProgress,
            now,
            telemetry.BatteryVoltageDc,
            telemetry.BankSpec.SeriesBatteryCount,
            telemetry.BatteryPercentage);
    }

    public void Evaluate(
        bool onBattery,
        bool lowBattery,
        int? runtimeMinutes,
        bool isTestInProgress,
        DateTimeOffset? now = null,
        double? batteryVoltageDc = null,
        int seriesBatteryCount = 2,
        int? batteryPercentage = null)
    {
        lock (_syncLock)
        {
            DateTimeOffset timestamp = now ?? DateTimeOffset.UtcNow;
            _selfTestImmunityTracker.Update(isTestInProgress, timestamp);

            if (!onBattery)
            {
                HandleMainsPresent(lowBattery);
                goto DispatchAndReturn;
            }

            _outageCycleCount++;

            if (_isWarningActive && !_shutdownInitiated)
            {
                TickWarningLocked(timestamp);
            }

            if (_outageCycleCount < SafetyConstants.ConfirmationReadingThreshold || _shutdownInitiated)
            {
                goto DispatchAndReturn;
            }

            if (_isWarningPostponed && _postponeExpiresAt.HasValue && timestamp >= _postponeExpiresAt.Value)
            {
                _isWarningPostponed = false;
                _postponeExpiresAt = null;
            }

            if (_selfTestImmunityTracker.IsImmunityActive(isTestInProgress, timestamp))
            {
                goto DispatchAndReturn;
            }

            var context = new ShutdownEvaluationContext(
                lowBattery,
                runtimeMinutes,
                _runtimeThresholdMinutes,
                batteryVoltageDc,
                seriesBatteryCount,
                batteryPercentage,
                _criticalBatteryPercentThreshold);

            foreach (IShutdownTriggerRule rule in _triggerRules)
            {
                ShutdownTriggerEvaluation evaluation = rule.Evaluate(context);
                if (!evaluation.Applies)
                {
                    continue;
                }

                if (!evaluation.IsTriggered)
                {
                    if (!_isWarningActive)
                    {
                        _lowRuntimeCycleCount = 0;
                    }

                    goto DispatchAndReturn;
                }

                if (!evaluation.RequiresDebounce)
                {
                    if (_isWarningActive)
                    {
                        ClearWarningStateLocked();
                    }

                    _isWarningPostponed = false;
                    _postponeExpiresAt = null;
                    TriggerShutdownLocked(evaluation.TriggerReason);
                    goto DispatchAndReturn;
                }

                if (_isWarningActive)
                {
                    goto DispatchAndReturn;
                }

                if (_isWarningPostponed)
                {
                    _lowRuntimeCycleCount = 0;
                    goto DispatchAndReturn;
                }

                EvaluateDepletionCycleLocked(evaluation.TriggerReason, timestamp);
                goto DispatchAndReturn;
            }

            if (!_isWarningActive)
            {
                _lowRuntimeCycleCount = 0;
            }
        }

    DispatchAndReturn:
        DispatchPendingWarningEvents();
    }

    public void TickWarning(DateTimeOffset? now = null)
    {
        lock (_syncLock)
        {
            if (!_isWarningActive || _shutdownInitiated)
            {
                return;
            }

            DateTimeOffset timestamp = now ?? DateTimeOffset.UtcNow;
            TickWarningLocked(timestamp);
        }

        DispatchPendingWarningEvents();
    }

    public void PostponeWarning(TimeSpan? duration = null, DateTimeOffset? now = null)
    {
        lock (_syncLock)
        {
            if (!_isWarningActive)
            {
                return;
            }

            DateTimeOffset timestamp = now ?? DateTimeOffset.UtcNow;
            TimeSpan effectiveDuration = duration ?? TimeSpan.FromMinutes(SafetyConstants.DefaultPostponeMinutes);
            if (effectiveDuration < TimeSpan.Zero)
            {
                effectiveDuration = TimeSpan.Zero;
            }

            ClearWarningStateLocked();
            _lowRuntimeCycleCount = 0;
            _isWarningPostponed = true;
            _postponeExpiresAt = timestamp + effectiveDuration;
        }

        DispatchPendingWarningEvents();
    }

    public void CommitShutdownNow()
    {
        lock (_syncLock)
        {
            if (!_isWarningActive || _shutdownInitiated)
            {
                return;
            }

            string reason = _warningReason;
            ClearWarningStateLocked();
            _isWarningPostponed = false;
            _postponeExpiresAt = null;
            TriggerShutdownLocked(reason);
        }

        DispatchPendingWarningEvents();
    }

    private void TickWarningLocked(DateTimeOffset timestamp)
    {
        if (!_isWarningActive || _shutdownInitiated || !_warningStartedAtUtc.HasValue)
        {
            return;
        }

        double elapsedSeconds = Math.Max(0.0, (timestamp - _warningStartedAtUtc.Value).TotalSeconds);
        int remaining = Math.Min(
            _warningSecondsRemaining,
            Math.Max(0, _warningTotalSeconds - (int)Math.Floor(elapsedSeconds)));

        if (remaining <= 0)
        {
            string reason = _warningReason;
            ClearWarningStateLocked();
            TriggerShutdownLocked(reason);
            return;
        }

        if (remaining != _warningSecondsRemaining)
        {
            _warningSecondsRemaining = remaining;
            _pendingWarningEvents.Enqueue(new PreShutdownWarningState(
                IsActive: true,
                SecondsRemaining: _warningSecondsRemaining,
                TotalSeconds: _warningTotalSeconds,
                Reason: _warningReason,
                ExpiresAtUtc: _warningStartedAtUtc.Value.AddSeconds(_warningTotalSeconds)));
        }
    }

    private void ClearWarningStateLocked()
    {
        if (_isWarningActive)
        {
            _pendingWarningEvents.Enqueue(new PreShutdownWarningState(
                IsActive: false,
                SecondsRemaining: 0,
                TotalSeconds: 0,
                Reason: string.Empty,
                ExpiresAtUtc: null));
        }

        _isWarningActive = false;
        _warningSecondsRemaining = 0;
        _warningTotalSeconds = 0;
        _warningStartedAtUtc = null;
        _warningReason = string.Empty;
    }

    private void HandleMainsPresent(bool lowBattery)
    {
        ClearWarningStateLocked();
        _isWarningPostponed = false;
        _postponeExpiresAt = null;

        if (_shutdownInitiated)
        {
            _shutdownPort.AbortShutdown();
            _notificationPort.ShowNotification(
                "Utility power restored",
                "Main electrical supply is normal. UPS is operating online.",
                NotificationSeverity.Info,
                NotificationKind.AcRestored);
            _shutdownInitiated = false;
        }

        _outageCycleCount = 0;
        _lowRuntimeCycleCount = 0;

        if (lowBattery)
        {
            _notificationPort.ShowNotification(
                "Weak battery warning",
                "Battery voltage drop detected while utility power is present. Consider replacing batteries.",
                NotificationSeverity.Warning,
                NotificationKind.WeakBattery);
        }
    }

    private void EvaluateDepletionCycleLocked(string triggerReason, DateTimeOffset timestamp)
    {
        _lowRuntimeCycleCount++;
        if (_lowRuntimeCycleCount < SafetyConstants.ConfirmationReadingThreshold)
        {
            return;
        }

        if (_preShutdownWarningSeconds > 0)
        {
            _isWarningActive = true;
            _warningTotalSeconds = _preShutdownWarningSeconds;
            _warningSecondsRemaining = _preShutdownWarningSeconds;
            _warningStartedAtUtc = timestamp;
            _warningReason = triggerReason;
            _pendingWarningEvents.Enqueue(new PreShutdownWarningState(
                IsActive: true,
                SecondsRemaining: _warningSecondsRemaining,
                TotalSeconds: _warningTotalSeconds,
                Reason: _warningReason,
                ExpiresAtUtc: timestamp.AddSeconds(_warningTotalSeconds)));
            return;
        }

        TriggerShutdownLocked(triggerReason);
    }

    private void DispatchPendingWarningEvents()
    {
        lock (_syncLock)
        {
            if (_isDispatchingWarningEvents || _pendingWarningEvents.Count == 0)
            {
                return;
            }

            _isDispatchingWarningEvents = true;
        }

        bool completedNormally = false;
        try
        {
            while (true)
            {
                PreShutdownWarningState nextState;
                lock (_syncLock)
                {
                    if (_pendingWarningEvents.Count == 0)
                    {
                        _isDispatchingWarningEvents = false;
                        completedNormally = true;
                        return;
                    }

                    nextState = _pendingWarningEvents.Dequeue();
                }

                PreShutdownWarningChanged?.Invoke(nextState);
            }
        }
        finally
        {
            if (!completedNormally)
            {
                lock (_syncLock)
                {
                    _pendingWarningEvents.Clear();
                    _isDispatchingWarningEvents = false;
                }
            }
        }
    }

    private void TriggerShutdownLocked(string reason)
    {
        _shutdownInitiated = true;
        _shutdownPort.InitiateShutdown(_dryRun, reason);

        if (_dryRun)
        {
            _notificationPort.ShowNotification(
                "Shutdown simulation (Dry-Run)",
                "Emergency shutdown condition was met. PC will not shut down due to simulation mode.",
                NotificationSeverity.Info,
                NotificationKind.DryRunShutdown);
        }
        else
        {
            _notificationPort.ShowNotification(
                "Critical low battery",
                "UPS battery reached critical level. Initiating safe system shutdown.",
                NotificationSeverity.Critical,
                NotificationKind.CriticalLowBattery);
        }
    }
}
