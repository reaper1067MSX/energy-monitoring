using VoltTray.Core.Battery;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Safety;
using System;
using System.Collections.Generic;
using VoltTray.Tests.ObjectMothers;
using Xunit;

namespace VoltTray.Tests;

public class ShutdownCoordinatorTests
{
    private class FakeShutdownPort : ISafetyShutdownPort
    {
        public int InitiateShutdownCalls { get; private set; }
        public int AbortShutdownCalls { get; private set; }
        public bool LastDryRun { get; private set; }
        public string? LastReason { get; private set; }

        public bool InitiateShutdown(bool dryRun, string reason)
        {
            InitiateShutdownCalls++;
            LastDryRun = dryRun;
            LastReason = reason;
            return true;
        }

        public bool AbortShutdown()
        {
            AbortShutdownCalls++;
            return true;
        }
    }

    private class FakeNotificationPort : INotificationPort
    {
        public List<(string Title, string Message, NotificationSeverity Severity)> Notifications { get; } = new();

        public void ShowNotification(string title, string message, NotificationSeverity severity)
        {
            Notifications.Add((title, message, severity));
        }
    }

    private readonly FakeShutdownPort _shutdownPort = new();
    private readonly FakeNotificationPort _notificationPort = new();
    private readonly ShutdownCoordinator _coordinator;

    public ShutdownCoordinatorTests()
    {
        _coordinator = new ShutdownCoordinator(_shutdownPort, _notificationPort)
        {
            DryRun = false // default to false in specific test unless testing dry-run
        };
    }

    [Fact]
    public void Evaluate_MainsPresent_LowBattery_SuppressesShutdownAndEmitsWeakWarning()
    {
        _coordinator.Evaluate(onBattery: false, lowBattery: true, runtimeMinutes: 25, isTestInProgress: false);

        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
        Assert.Single(_notificationPort.Notifications);
        Assert.Equal("Weak battery warning", _notificationPort.Notifications[0].Title);
        Assert.Equal(NotificationSeverity.Warning, _notificationPort.Notifications[0].Severity);
    }

    [Fact]
    public void Evaluate_SingleCycleGlitch_DoesNotTriggerShutdown()
    {
        // 1 cycle of outage glitch
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 3, isTestInProgress: false);
        Assert.Equal(1, _coordinator.OutageCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Mains restored immediately
        _coordinator.Evaluate(onBattery: false, lowBattery: false, runtimeMinutes: 25, isTestInProgress: false);
        Assert.Equal(0, _coordinator.OutageCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void Evaluate_ConfirmedOutage_ImmediateLowBatteryTrip_BypassesDebounce()
    {
        // Cycle 1: Outage begins
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false);
        Assert.Equal(1, _coordinator.OutageCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Cycle 2: Outage confirmed & Low battery asserted -> immediate trip!
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: false);
        Assert.Equal(2, _coordinator.OutageCycleCount);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.False(_shutdownPort.LastDryRun);

        // Cycle 3: Still low battery -> does not repeat trigger
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: false);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void Evaluate_ConfirmedOutage_LowRuntimeDebounce_TriggersOnSecondConsecutiveCycle()
    {
        // Cycle 1: Outage begins
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Cycle 2: Confirmed outage, runtime drops to 4 min (cycle 1 of debounce)
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false);
        Assert.Equal(1, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Cycle 3: Runtime remains <= 5 min for 2nd consecutive cycle -> triggers shutdown!
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false);
        Assert.Equal(2, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);

        // Cycle 4: Continues in low runtime -> does not trigger again
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 3, isTestInProgress: false);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void Evaluate_ConfirmedOutage_RuntimeFluctuation_ResetsDebounce()
    {
        // Outage confirmed
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false);
        Assert.Equal(1, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Runtime temporarily rises above 5 min -> debounce resets
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 6, isTestInProgress: false);
        Assert.Equal(0, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Runtime drops again -> cycle 1 of new debounce
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false);
        Assert.Equal(1, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Second consecutive cycle at threshold (5 min) now triggers shutdown
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 5, isTestInProgress: false);
        Assert.Equal(2, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void Evaluate_MainsRestoredBeforeCommit_AbortsShutdownAndEmitsRestoredNotification()
    {
        // Confirmed outage + low battery -> shutdown initiated
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false);
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: false);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.True(_coordinator.IsShutdownInitiated);

        // Mains restores
        _coordinator.Evaluate(onBattery: false, lowBattery: false, runtimeMinutes: 25, isTestInProgress: false);
        Assert.Equal(1, _shutdownPort.AbortShutdownCalls);
        Assert.False(_coordinator.IsShutdownInitiated);

        var restoreNotification = _notificationPort.Notifications.Find(n => n.Title == "Utility power restored");
        Assert.NotNull(restoreNotification.Title);
        Assert.Equal(NotificationSeverity.Info, restoreNotification.Severity);
    }

    [Fact]
    public void Evaluate_SelfTestImmunity_SuppressesShutdownFor15Seconds_ThenTriggersIfOutagePersists()
    {
        var t0 = new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

        // Start self-test
        _coordinator.Evaluate(onBattery: false, lowBattery: false, runtimeMinutes: 25, isTestInProgress: true, now: t0);

        // Outage occurs at t = 5s and confirmed at t = 7s during test
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: true, now: t0.AddSeconds(5));
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: true, now: t0.AddSeconds(7));

        // Suppressed by 15s immunity!
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // At t = 16s, 15s immunity expires, outage and low battery persist -> triggers shutdown!
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: true, now: t0.AddSeconds(16));
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void Evaluate_DryRunMode_CallsPortWithDryRunTrueAndEmitsSimulationToast()
    {
        _coordinator.DryRun = true;

        // Outage confirmed + low battery
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false);
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: false);

        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.True(_shutdownPort.LastDryRun);

        var simToast = _notificationPort.Notifications.Find(n => n.Title == "Shutdown simulation (Dry-Run)");
        Assert.NotNull(simToast.Title);
        Assert.Equal(NotificationSeverity.Info, simToast.Severity);
    }

    [Fact]
    public void Evaluate_TelemetryWithDecoupledPowerStatus_EmitsWeakBatteryWarningOnMainsEvenDuringSelfTest()
    {
        var mainsWeakBattery = TelemetryMother.CreateLineNormal() with
        {
            IsTestInProgress = true,
            PowerStatus = new PowerStatus(
                IsOnBattery: false,
                IsBatteryLow: true,
                IsAvrActive: false,
                IsFault: false,
                IsLineInteractive: true,
                IsSelfTestActive: true,
                IsShutdownActive: false,
                IsBeeperActive: false)
        };

        _coordinator.Evaluate(mainsWeakBattery);

        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
        Assert.Contains(_notificationPort.Notifications, n => n.Title == "Weak battery warning");
    }

    [Fact]
    public void Evaluate_UnconfiguredRuntime_UsesPer12VBlockDcVoltageCutoffOnSecondReading()
    {
        var bank12V = new BatteryBankSpec(SeriesBatteryCount: 1, NominalVoltageDc: 12.0, RatedCapacityAh: null);
        var highVoltageUnconfigured = TelemetryMother.CreateOnBattery(batV: 11.4, bankSpec: bank12V) with
        {
            EstimatedRuntimeMinutes = null,
            PowerStatus = new PowerStatus(true, false, false, false, true, false, false, false)
        };
        var cutoffVoltageUnconfigured = highVoltageUnconfigured with { BatteryVoltageDc = 10.8 };

        // Outage confirmed above 10.8 V/block -> no shutdown
        _coordinator.Evaluate(highVoltageUnconfigured);
        _coordinator.Evaluate(highVoltageUnconfigured);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Two consecutive readings <= 10.8 V/block -> initiates shutdown on 2nd reading
        _coordinator.Evaluate(cutoffVoltageUnconfigured);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        _coordinator.Evaluate(cutoffVoltageUnconfigured);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void Evaluate_SelfTestImmunity_DoesNotRearmImmediatelyWithoutCooldown()
    {
        var t0 = new DateTimeOffset(2026, 10, 30, 12, 0, 0, TimeSpan.Zero);

        _coordinator.Evaluate(onBattery: false, lowBattery: false, runtimeMinutes: 25, isTestInProgress: true, now: t0);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: true, now: t0.AddSeconds(15.5));
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: true, now: t0.AddSeconds(16));
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);

        // Mains restores briefly & flag flickers 0 -> 1 inside 3s cooldown -> immunity must not re-arm
        _coordinator.Evaluate(onBattery: false, lowBattery: false, runtimeMinutes: 25, isTestInProgress: false, now: t0.AddSeconds(17));
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: true, now: t0.AddSeconds(18));
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: true, now: t0.AddSeconds(19));

        Assert.Equal(2, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void Evaluate_CriticalBatteryPercent_TriggersAfterTwoConsecutiveReadingsAtOrBelowThreshold()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.CriticalBatteryPercentThreshold = 20;
        _coordinator.PreShutdownWarningSeconds = 0;

        // Cycle 1: Outage begins (battery 25% > 20%)
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0, batteryPercentage: 25);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Cycle 2: Confirmed outage, first reading at <= 20% -> debounced (1/2)
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(2), batteryPercentage: 20);
        Assert.Equal(1, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Cycle 3: Second consecutive reading at <= 20% -> triggers shutdown!
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(4), batteryPercentage: 19);
        Assert.Equal(2, _coordinator.LowRuntimeCycleCount);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.False(_shutdownPort.LastDryRun);
        Assert.Contains("20%", _shutdownPort.LastReason);
    }

    [Fact]
    public void Evaluate_AboveCriticalBatteryPercent_DoesNotMaskRuntimeThresholdRule()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.CriticalBatteryPercentThreshold = 20;
        _coordinator.RuntimeThresholdMinutes = 5;
        _coordinator.PreShutdownWarningSeconds = 0;

        // Outage confirmed + 1st low-runtime reading while batteryPercentage = 35 > 20
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0, batteryPercentage: 40);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(2), batteryPercentage: 35);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // 2nd consecutive low-runtime reading -> RuntimeThresholdTriggerRule triggers shutdown
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(4), batteryPercentage: 35);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.False(_shutdownPort.LastDryRun);
        Assert.Contains("runtime", _shutdownPort.LastReason, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null, 10)]
    [InlineData(0, 10)]
    [InlineData(-5, 10)]
    [InlineData(20, null)]
    public void Evaluate_NullOrDisabledCriticalPercentThreshold_OrNullBatteryPercent_IsIgnored(int? threshold, int? batteryPercent)
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.CriticalBatteryPercentThreshold = threshold;
        _coordinator.RuntimeThresholdMinutes = 5;

        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 15, isTestInProgress: false, now: t0, batteryPercentage: batteryPercent);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 15, isTestInProgress: false, now: t0.AddSeconds(2), batteryPercentage: batteryPercent);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 15, isTestInProgress: false, now: t0.AddSeconds(4), batteryPercentage: batteryPercent);

        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void TickWarning_CountsDownFromStartTimestampWithoutNewTelemetryAndCommitsAtZero()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;
        var emittedStates = new List<PreShutdownWarningState>();
        _coordinator.PreShutdownWarningChanged += emittedStates.Add;

        // Confirm outage and trigger 2 consecutive low-battery-percent cycles at t0
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 25);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 18);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0, batteryPercentage: 18);

        Assert.True(_coordinator.IsWarningActive);
        Assert.Equal(60, _coordinator.WarningSecondsRemaining);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
        Assert.Single(emittedStates);
        Assert.True(emittedStates[0].IsActive);
        Assert.Equal(60, emittedStates[0].SecondsRemaining);

        // Advance via TickWarning without any new Evaluate frames
        _coordinator.TickWarning(t0.AddSeconds(30));
        Assert.True(_coordinator.IsWarningActive);
        Assert.Equal(30, _coordinator.WarningSecondsRemaining);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
        Assert.Equal(2, emittedStates.Count);
        Assert.Equal(30, emittedStates[1].SecondsRemaining);

        // Countdown reaches 0 -> commits InitiateShutdown and emits IsActive: false
        _coordinator.TickWarning(t0.AddSeconds(60));
        Assert.False(_coordinator.IsWarningActive);
        Assert.Equal(0, _coordinator.WarningSecondsRemaining);
        Assert.True(_coordinator.IsShutdownInitiated);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.False(_shutdownPort.LastDryRun);
        Assert.Equal(3, emittedStates.Count);
        Assert.False(emittedStates[2].IsActive);
        Assert.Equal(0, emittedStates[2].SecondsRemaining);
    }

    [Fact]
    public void Evaluate_DryRunTrueWithPreShutdownWarning_RunsCountdownBeforeSimulatedShutdown()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.DryRun = true;
        _coordinator.PreShutdownWarningSeconds = 30;
        var emittedStates = new List<PreShutdownWarningState>();
        _coordinator.PreShutdownWarningChanged += emittedStates.Add;

        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0, batteryPercentage: 30);

        Assert.True(_coordinator.IsWarningActive);
        Assert.Equal(30, _coordinator.WarningSecondsRemaining);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        _coordinator.TickWarning(t0.AddSeconds(15));
        Assert.True(_coordinator.IsWarningActive);
        Assert.Equal(15, _coordinator.WarningSecondsRemaining);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        _coordinator.TickWarning(t0.AddSeconds(30));
        Assert.False(_coordinator.IsWarningActive);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.True(_shutdownPort.LastDryRun);
        Assert.Contains(emittedStates, s => !s.IsActive);
        Assert.Contains(_notificationPort.Notifications, n => n.Title == "Shutdown simulation (Dry-Run)");
    }

    [Fact]
    public void Evaluate_HardwareLowBatterySignal_BypassesActiveCountdownAndPostponeLatch()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;
        var emittedStates = new List<PreShutdownWarningState>();
        _coordinator.PreShutdownWarningChanged += emittedStates.Add;

        // Trigger active warning and postpone it
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0, batteryPercentage: 30);
        Assert.True(_coordinator.IsWarningActive);

        _coordinator.PostponeWarning(now: t0);
        Assert.False(_coordinator.IsWarningActive);
        Assert.True(_coordinator.IsWarningPostponed);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // Hardware lowBattery == true bypasses postpone latch and initiates immediately
        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(10), batteryPercentage: 15);
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.False(_shutdownPort.LastDryRun);
        Assert.False(_coordinator.IsWarningActive);
        Assert.False(_coordinator.IsWarningPostponed);
        Assert.Null(_coordinator.PostponeExpiresAt);
    }

    [Fact]
    public void Evaluate_HardwareLowBatterySignal_CancelsActiveCountdownAndCommitsImmediately()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;
        var emittedStates = new List<PreShutdownWarningState>();
        _coordinator.PreShutdownWarningChanged += emittedStates.Add;

        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0, batteryPercentage: 30);
        Assert.True(_coordinator.IsWarningActive);

        _coordinator.Evaluate(onBattery: true, lowBattery: true, runtimeMinutes: 1, isTestInProgress: false, now: t0.AddSeconds(5), batteryPercentage: 10);

        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.False(_coordinator.IsWarningActive);
        Assert.Equal(0, _coordinator.WarningSecondsRemaining);
        Assert.False(emittedStates[^1].IsActive);
    }

    [Fact]
    public void Evaluate_MainsRestorationDuringWarning_CancelsWarningClearsPostponeLatchAndNeverShutsDown()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;
        var emittedStates = new List<PreShutdownWarningState>();
        _coordinator.PreShutdownWarningChanged += emittedStates.Add;

        // Enter active warning
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0, batteryPercentage: 30);
        Assert.True(_coordinator.IsWarningActive);

        // Restore mains power
        _coordinator.Evaluate(onBattery: false, lowBattery: false, runtimeMinutes: 25, isTestInProgress: false, now: t0.AddSeconds(10), batteryPercentage: 32);

        Assert.False(_coordinator.IsWarningActive);
        Assert.Equal(0, _coordinator.WarningSecondsRemaining);
        Assert.False(_coordinator.IsWarningPostponed);
        Assert.Null(_coordinator.PostponeExpiresAt);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
        Assert.Equal(0, _shutdownPort.AbortShutdownCalls);
        Assert.False(emittedStates[^1].IsActive);

        // Also verify mains clears an active postpone latch
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(20), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(22), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(24), batteryPercentage: 30);
        _coordinator.PostponeWarning(now: t0.AddSeconds(24));
        Assert.True(_coordinator.IsWarningPostponed);

        _coordinator.Evaluate(onBattery: false, lowBattery: false, runtimeMinutes: 25, isTestInProgress: false, now: t0.AddSeconds(30), batteryPercentage: 32);
        Assert.False(_coordinator.IsWarningPostponed);
        Assert.Null(_coordinator.PostponeExpiresAt);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void CommitShutdownNow_CommitsImmediatelyWhenWarningActive_AndIsNoOpWhenInactive()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;
        var emittedStates = new List<PreShutdownWarningState>();
        _coordinator.PreShutdownWarningChanged += emittedStates.Add;

        // No-op when warning is inactive
        _coordinator.CommitShutdownNow();
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
        Assert.Empty(emittedStates);

        // Activate warning
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0, batteryPercentage: 30);
        Assert.True(_coordinator.IsWarningActive);

        // Immediate commit
        _coordinator.CommitShutdownNow();
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
        Assert.True(_coordinator.IsShutdownInitiated);
        Assert.False(_coordinator.IsWarningActive);
        Assert.Equal(0, _coordinator.WarningSecondsRemaining);
        Assert.False(emittedStates[^1].IsActive);

        // Second call is an idempotent no-op
        _coordinator.CommitShutdownNow();
        Assert.Equal(1, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public void PostponeWarning_Default5MinLatchSuppressesUntilExpiryAndRequiresTwoFreshReadingsAfterwards()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;
        var emittedStates = new List<PreShutdownWarningState>();
        _coordinator.PreShutdownWarningChanged += emittedStates.Add;

        // No-op when warning is inactive
        _coordinator.PostponeWarning(now: t0);
        Assert.False(_coordinator.IsWarningPostponed);
        Assert.Null(_coordinator.PostponeExpiresAt);
        Assert.Empty(emittedStates);

        // Trigger warning at t0
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 15);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0, batteryPercentage: 15);
        Assert.True(_coordinator.IsWarningActive);

        // Postpone with default duration (5 min)
        _coordinator.PostponeWarning(now: t0);
        Assert.False(_coordinator.IsWarningActive);
        Assert.Equal(0, _coordinator.WarningSecondsRemaining);
        Assert.True(_coordinator.IsWarningPostponed);
        Assert.Equal(t0.AddMinutes(5), _coordinator.PostponeExpiresAt);
        Assert.False(emittedStates[^1].IsActive);

        // Continued low battery before expiry is suppressed
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(60), batteryPercentage: 15);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(299), batteryPercentage: 15);
        Assert.False(_coordinator.IsWarningActive);
        Assert.True(_coordinator.IsWarningPostponed);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);

        // At t = 301s (after 5-min expiry), latch clears and 1st fresh reading starts debounce (1/2)
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(301), batteryPercentage: 15);
        Assert.False(_coordinator.IsWarningPostponed);
        Assert.Null(_coordinator.PostponeExpiresAt);
        Assert.False(_coordinator.IsWarningActive);
        Assert.Equal(1, _coordinator.LowRuntimeCycleCount);

        // 2nd fresh reading at t = 303s restarts pre-shutdown warning cleanly
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 18, isTestInProgress: false, now: t0.AddSeconds(303), batteryPercentage: 15);
        Assert.True(_coordinator.IsWarningActive);
        Assert.Equal(60, _coordinator.WarningSecondsRemaining);
        Assert.Equal(0, _shutdownPort.InitiateShutdownCalls);
    }

    [Fact]
    public async Task ConcurrentEvaluateTickAndPostpone_DoesNotThrowOrDeadlockWhenSubscribersReadCoordinatorState()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 10;

        // Verify PreShutdownWarningChanged is raised outside the lock: reading coordinator properties inside handler must not deadlock.
        _coordinator.PreShutdownWarningChanged += state =>
        {
            _ = state;
            _ = _coordinator.IsWarningActive;
            _ = _coordinator.WarningSecondsRemaining;
            _ = _coordinator.IsWarningPostponed;
        };

        using var startGate = new ManualResetEventSlim(false);
        var tasks = new List<Task>();

        for (int worker = 0; worker < 6; worker++)
        {
            int workerId = worker;
            tasks.Add(Task.Run(() =>
            {
                startGate.Wait();
                for (int i = 0; i < 100; i++)
                {
                    DateTimeOffset ts = t0.AddMilliseconds((workerId * 100) + i * 50);
                    switch ((workerId + i) % 3)
                    {
                        case 0:
                            _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 3, isTestInProgress: false, now: ts, batteryPercentage: 15);
                            break;
                        case 1:
                            _coordinator.TickWarning(ts);
                            break;
                        default:
                            _coordinator.PostponeWarning(TimeSpan.FromMilliseconds(200), ts);
                            break;
                    }
                }
            }));
        }

        startGate.Set();
        Task allTasks = Task.WhenAll(tasks);
        Task completed = await Task.WhenAny(allTasks, Task.Delay(TimeSpan.FromSeconds(5)));
        Assert.Same(allTasks, completed);
        await allTasks;
    }

    [Fact]
    public void ReentrantSubscriber_CallingPostponeWarning_DeliversEventsOutOfOrderToSubsequentSubscribers()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;

        var secondSubscriberHistory = new List<bool>();
        _coordinator.PreShutdownWarningChanged += state =>
        {
            if (state.IsActive)
            {
                _coordinator.PostponeWarning(now: t0);
            }
        };
        _coordinator.PreShutdownWarningChanged += state => secondSubscriberHistory.Add(state.IsActive);

        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0, batteryPercentage: 30);

        Assert.False(_coordinator.IsWarningActive);
        Assert.True(_coordinator.IsWarningPostponed);
        Assert.NotEmpty(secondSubscriberHistory);
        Assert.False(secondSubscriberHistory[^1]);
    }

    [Fact]
    public void ReentrantSubscriber_CallingCommitShutdownNow_DeliversEventsOutOfOrderToSubsequentSubscribers()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 60;

        var secondSubscriberHistory = new List<bool>();
        _coordinator.PreShutdownWarningChanged += state =>
        {
            if (state.IsActive)
            {
                _coordinator.CommitShutdownNow();
            }
        };
        _coordinator.PreShutdownWarningChanged += state => secondSubscriberHistory.Add(state.IsActive);

        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 10, isTestInProgress: false, now: t0.AddSeconds(-4), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2), batteryPercentage: 30);
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0, batteryPercentage: 30);

        Assert.False(_coordinator.IsWarningActive);
        Assert.True(_coordinator.IsShutdownInitiated);
        Assert.NotEmpty(secondSubscriberHistory);
        Assert.False(secondSubscriberHistory[^1]);
    }

    [Fact]
    public void TickWarning_NonMonotonicTimestamp_DoesNotIncreaseRemainingSecondsBackwards()
    {
        var t0 = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        _coordinator.PreShutdownWarningSeconds = 10;

        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-4));
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0.AddSeconds(-2));
        _coordinator.Evaluate(onBattery: true, lowBattery: false, runtimeMinutes: 4, isTestInProgress: false, now: t0);
        Assert.Equal(10, _coordinator.WarningSecondsRemaining);

        _coordinator.TickWarning(t0.AddSeconds(4));
        Assert.Equal(6, _coordinator.WarningSecondsRemaining);

        // Clock moves backwards by 2s
        _coordinator.TickWarning(t0.AddSeconds(2));
        Assert.True(_coordinator.WarningSecondsRemaining <= 6, $"Expected <= 6, got {_coordinator.WarningSecondsRemaining}");
    }
}
