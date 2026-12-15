using VoltTray.UI.Tray;
using VoltTray.UI.Popover;
using VoltTray.Core.Events;
using VoltTray.Core.Updates;
using VoltTray.Hosting;
using VoltTray.UI.Tokens;

namespace VoltTray.Subscribers;

/// <summary>Keeps the tray icon and tooltip aligned with telemetry and monitoring status.</summary>
public sealed class TrayStatusSubscriber : IDisposable
{
    private readonly IDisposable _telemetrySubscription;
    private readonly IDisposable _statusSubscription;
    private readonly IDisposable _updateSubscription;

    public TrayStatusSubscriber(IEventBus eventBus, ITrayIconView trayIcon, SplitCockpitPresenter presenter)
    {
        ArgumentNullException.ThrowIfNull(eventBus);
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(presenter);

        _telemetrySubscription = eventBus.Subscribe<TelemetryReceived>(
            received => presenter.UpdateTelemetry(received.Telemetry));
        _statusSubscription = eventBus.Subscribe<MonitoringStatusChanged>(changed =>
        {
            trayIcon.UpdateIcon(changed.State, HostConstants.UnknownBatteryPercentage, DesignTokens.Sizes.DefaultDpi);
            trayIcon.SetTooltip(SplitCockpitPresenter.FormatTooltip(
                changed.State,
                HostConstants.UnknownBatteryPercentage,
                runtimeMinutes: null));
        });
        _updateSubscription = eventBus.Subscribe<AppUpdateStatusChanged>(changed =>
        {
            bool hasUpdate = changed.State.Status is AppUpdateStatus.UpdateAvailable or AppUpdateStatus.ReadyToInstall &&
                             !string.IsNullOrWhiteSpace(changed.State.AvailableRelease?.Version);
            trayIcon.SetUpdateAvailable(hasUpdate, changed.State.AvailableRelease?.Version);
        });
    }

    public void Dispose()
    {
        _telemetrySubscription.Dispose();
        _statusSubscription.Dispose();
        _updateSubscription.Dispose();
    }
}
