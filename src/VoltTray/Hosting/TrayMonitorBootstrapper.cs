using Microsoft.Extensions.DependencyInjection;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.History;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;
using VoltTray.Infrastructure.DependencyInjection;
using VoltTray.Shared;
using VoltTray.Subscribers;
using VoltTray.UI.DependencyInjection;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;
using VoltTray.UI.Settings;
using VoltTray.UI.TaskbarPill;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tray;

namespace VoltTray.Hosting;

/// <summary>
/// Composition root for the interactive tray monitor using Microsoft.Extensions.DependencyInjection.
/// Composes layer DI extensions and resolves strictly through interface contracts.
/// </summary>
public sealed class TrayMonitorBootstrapper : IDisposable
{
    private readonly TrayMonitorLaunchOptions _options;
    private readonly UpsModelPreset _activeRuntimeModel;
    private readonly IUpsDevicePort _rawPort;
    private readonly ServiceProvider _serviceProvider;
    private readonly ITrayIconView _trayIconView;
    private readonly ITaskbarPillView _taskbarPillView;
    private readonly IUserSettingsStore _settingsStore;
    private readonly IStartupRegistrationPort _startupRegistrationPort;
    private readonly ISettingsView _settingsView;
    private readonly ITooltipContentSink _tooltipSink;
    private TrayIconMode _iconMode;
    private bool _anchorPillNextToClock;

    public IHostLifecycle Lifecycle { get; }
    public int EffectivePollingIntervalMs { get; }

    public TrayMonitorBootstrapper(
        TrayMonitorLaunchOptions options,
        Func<IUpsDevicePort> upsPortFactory,
        IUserSettingsStore? settingsStoreOverride = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(upsPortFactory);

        _options = options;
        _rawPort = upsPortFactory();

        var services = new ServiceCollection();
        services.AddVoltTrayInfrastructure(() => _rawPort);
        if (settingsStoreOverride != null)
        {
            services.AddSingleton(settingsStoreOverride);
        }

        using ServiceProvider probeProvider = services.BuildServiceProvider();
        IUserSettingsStore initialStore = probeProvider.GetRequiredService<IUserSettingsStore>();
        UserSettings settings = initialStore.Load();
        _activeRuntimeModel = options.SelectedModel ?? settings.SelectedModel;
        _iconMode = ResolveInitialIconMode(options, initialStore, settings);
        _anchorPillNextToClock = settings.AnchorPillNextToClock;
        ThemePreference initialThemePreference = settings.ThemePreference;
        EffectivePollingIntervalMs = options.HasExplicitInterval
            ? options.PollingIntervalMs
            : settings.PollingIntervalMs;

        services.AddVoltTrayUi(
            enableTaskbarPill: true,
            showTrayIcon: _iconMode == TrayIconMode.Short,
            anchorNextToClockProvider: () => _anchorPillNextToClock);

        services.AddSingleton<IHostLifecycle>(sp => new HostLifecycle(
            sp.GetRequiredService<IUpsDevicePort>(),
            sp.GetRequiredService<ISafetyShutdownPort>(),
            sp.GetRequiredService<INotificationPort>(),
            sp.GetRequiredService<ITrayIconView>(),
            sp.GetRequiredService<IPopoverView>(),
            sp.GetRequiredService<IExitDialogView>(),
            sp.GetRequiredService<IScreenPlacementProvider>(),
            sp.GetRequiredService<ITelemetryDiagnosticSink>(),
            sp.GetRequiredService<IExecutionBoundary>(),
            delegateDiagnosticsToPort: true,
            eventBus: null,
            appThemeProvider: WindowsThemeDetector.GetAppTheme,
            contextMenu: sp.GetRequiredService<IContextMenuView>(),
            isCompactIconModeProvider: () => _iconMode == TrayIconMode.Short,
            toggleIconModeAction: ToggleIconMode,
            initialThemePreference: initialThemePreference,
            onThemePreferenceChanged: pref => sp.GetRequiredService<IUserSettingsStore>().SaveThemePreference(pref),
            historyTracker: sp.GetRequiredService<ITelemetryHistoryTracker>(),
            criticalAlertView: sp.GetRequiredService<ICriticalAlertView>()));

        services.AddSingleton(sp => new TaskbarPillSubscriber(
            sp.GetRequiredService<IHostLifecycle>().EventBus,
            sp.GetRequiredService<ITaskbarPillView>(),
            sp.GetRequiredService<IHostLifecycle>(),
            () => _iconMode == TrayIconMode.Large));
        services.AddSingleton(sp => new TooltipSubscriber(
            sp.GetRequiredService<IHostLifecycle>().EventBus,
            sp.GetRequiredService<ITooltipContentSink>(),
            sp.GetRequiredService<IHostLifecycle>(),
            () => _iconMode));
        services.AddSingleton(sp => new UpdateCheckScheduler(
            sp.GetRequiredService<IAppUpdateService>(),
            sp.GetRequiredService<IUserSettingsStore>(),
            sp.GetRequiredService<IHostLifecycle>().EventBus));

        _serviceProvider = services.BuildServiceProvider();
        _settingsStore = _serviceProvider.GetRequiredService<IUserSettingsStore>();
        _startupRegistrationPort = _serviceProvider.GetRequiredService<IStartupRegistrationPort>();
        _settingsView = _serviceProvider.GetRequiredService<ISettingsView>();
        _tooltipSink = _serviceProvider.GetRequiredService<ITooltipContentSink>();
        Lifecycle = _serviceProvider.GetRequiredService<IHostLifecycle>();
        _trayIconView = _serviceProvider.GetRequiredService<ITrayIconView>();
        _taskbarPillView = _serviceProvider.GetRequiredService<ITaskbarPillView>();
        _ = _serviceProvider.GetRequiredService<TaskbarPillSubscriber>();
        _ = _serviceProvider.GetRequiredService<TooltipSubscriber>();
        _ = _serviceProvider.GetRequiredService<UpdateCheckScheduler>();
        _trayIconView.OnTaskbarCreated += HandleTaskbarCreated;
        Lifecycle.SettingsRequested += HandleSettingsRequested;

        Lifecycle.ShutdownCoordinator.DryRun = options.IsDryRun || !settings.AutoShutdownEnabled;
        Lifecycle.ShutdownCoordinator.CriticalBatteryPercentThreshold = settings.CriticalBatteryPercent;
        Lifecycle.ShutdownCoordinator.PreShutdownWarningSeconds = settings.PreShutdownWarningSeconds;
        Lifecycle.AutoMuteOvernight = settings.AutoMuteOvernight;
    }

    public void Dispose()
    {
        Lifecycle.SettingsRequested -= HandleSettingsRequested;
        _trayIconView.OnTaskbarCreated -= HandleTaskbarCreated;
        _settingsView.Dispose();
        _serviceProvider.Dispose();
        _rawPort.Dispose();
    }

    internal static TrayIconMode ResolveInitialIconMode(
        TrayMonitorLaunchOptions options,
        IUserSettingsStore settingsStore,
        UserSettings settings)
    {
        if (options.SelectedIconMode is TrayIconMode explicitMode)
        {
            settingsStore.SaveIconMode(explicitMode);
            return explicitMode;
        }

        if (settings.IconMode is TrayIconMode savedMode)
        {
            return savedMode;
        }

        return TrayIconMode.Large;
    }

    private void ToggleIconMode()
    {
        SetIconMode(_iconMode == TrayIconMode.Large ? TrayIconMode.Short : TrayIconMode.Large);
    }

    private void SetIconMode(TrayIconMode targetMode)
    {
        _iconMode = targetMode;
        _settingsStore.SaveIconMode(_iconMode);

        bool isShort = _iconMode == TrayIconMode.Short;
        _trayIconView.SetTrayIconVisibility(isShort);

        if (isShort)
        {
            _taskbarPillView.Hide();
        }
        else if (Lifecycle.CurrentTelemetry is UpsTelemetry telemetry)
        {
            _taskbarPillView.Update(telemetry);
        }

        if (Lifecycle.CurrentTelemetry is UpsTelemetry activeTelemetry)
        {
            _tooltipSink.Update(TooltipMessage.FromTelemetry(activeTelemetry, _iconMode));
        }
    }

    private void HandleSettingsRequested()
    {
        UserSettings current = _settingsStore.Load() with
        {
            IconMode = _iconMode,
            StartWithWindows = _startupRegistrationPort.IsEnabled()
        };

        UITheme activeTheme = current.ThemePreference switch
        {
            ThemePreference.Dark => UITheme.Dark,
            ThemePreference.Light => UITheme.Light,
            _ => WindowsThemeDetector.GetAppTheme()
        };

        var context = new SettingsRequestContext(
            CurrentSettings: current,
            ActiveRuntimeModel: _activeRuntimeModel,
            ActiveTheme: activeTheme,
            ApplyAndPersistSettings: ApplyAndPersistSettings,
            TestConnectionAsync: TestUpsConnectionAsync,
            UpdateService: _serviceProvider.GetRequiredService<IAppUpdateService>());

        _settingsView.Show(context);
    }

    private Result<UserSettings> ApplyAndPersistSettings(UserSettings candidate)
    {
        Result startupResult = _startupRegistrationPort.SetEnabled(candidate.StartWithWindows);
        if (startupResult.IsFailure)
        {
            return Result<UserSettings>.Failure(startupResult.Error!);
        }

        _settingsStore.Save(candidate);

        Lifecycle.ShutdownCoordinator.DryRun = _options.IsDryRun || !candidate.AutoShutdownEnabled;
        Lifecycle.ShutdownCoordinator.CriticalBatteryPercentThreshold = candidate.CriticalBatteryPercent;
        Lifecycle.ShutdownCoordinator.PreShutdownWarningSeconds = candidate.PreShutdownWarningSeconds;
        Lifecycle.AutoMuteOvernight = candidate.AutoMuteOvernight;
        Lifecycle.UpdatePollingInterval(candidate.PollingIntervalMs);
        Lifecycle.ApplyThemePreference(candidate.ThemePreference);

        bool anchorChanged = _anchorPillNextToClock != candidate.AnchorPillNextToClock;
        _anchorPillNextToClock = candidate.AnchorPillNextToClock;

        if (candidate.IconMode is TrayIconMode targetMode && targetMode != _iconMode)
        {
            SetIconMode(targetMode);
        }
        else if (anchorChanged && _iconMode == TrayIconMode.Large)
        {
            UpsTelemetry activeTelemetry = Lifecycle.CurrentTelemetry ?? UpsTelemetry.CreateDefault();
            _taskbarPillView.Update(activeTelemetry);
        }

        return Result<UserSettings>.Success(candidate);
    }

    private async Task<Result<string>> TestUpsConnectionAsync(CancellationToken token)
    {
        bool wasDisconnected = Lifecycle.IsPaused || !_rawPort.IsConnected;
        if (wasDisconnected)
        {
            Result<string> connectResult = await _rawPort
                .ConnectAsync(customPath: null, cancellationToken: token)
                .ConfigureAwait(false);
            if (connectResult.IsFailure)
            {
                return Result<string>.Failure(connectResult.Error ?? new DomainError(
                    "settings.test_connection_failed",
                    "Could not connect to UPS device.",
                    ErrorCategory.DeviceNotFound));
            }
        }

        try
        {
            UpsTelemetry? sample = await _rawPort.ReadTelemetryAsync(DateTimeOffset.UtcNow, token).ConfigureAwait(false);
            if (sample is null)
            {
                return Result<string>.Failure(new DomainError(
                    "settings.test_connection_empty",
                    "No telemetry received from UPS device.",
                    ErrorCategory.TransportTimeout));
            }

            return Result<string>.Success(
                $"{sample.InputVoltageAc:F1} V AC · {sample.BatteryPercentage}% · {sample.EstimatedRuntimeMinutes} min");
        }
        finally
        {
            if (Lifecycle.IsPaused)
            {
                _rawPort.Disconnect();
            }
        }
    }

    private void HandleTaskbarCreated()
    {
        if (_iconMode == TrayIconMode.Large)
        {
            _taskbarPillView.HandleTaskbarCreated();
        }
    }
}
