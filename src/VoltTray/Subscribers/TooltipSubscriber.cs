using VoltTray.Core.Events;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;

namespace VoltTray.Subscribers;

/// <summary>
/// Application-layer Pub/Sub consumer pushing domain telemetry updates to the UI-agnostic tooltip sink.
/// </summary>
public sealed class TooltipSubscriber : IDisposable
{
    private readonly IDisposable _telemetrySubscription;
    private readonly IDisposable _statusSubscription;
    private readonly IDisposable _updateSubscription;
    private string? _availableUpdateVersion;

    public TooltipSubscriber(
        IEventBus eventBus,
        ITooltipContentSink tooltipSink,
        IHostLifecycle lifecycle,
        Func<TrayIconMode>? iconModeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(eventBus);
        ArgumentNullException.ThrowIfNull(tooltipSink);
        ArgumentNullException.ThrowIfNull(lifecycle);

        Func<TrayIconMode> resolveIconMode = iconModeProvider ?? (() => TrayIconMode.Large);

        _telemetrySubscription = eventBus.Subscribe<TelemetryReceived>(received =>
            tooltipSink.Update(TooltipMessage.FromTelemetry(received.Telemetry, resolveIconMode(), _availableUpdateVersion)));

        _statusSubscription = eventBus.Subscribe<MonitoringStatusChanged>(changed =>
        {
            UpsTelemetry telemetry = lifecycle.CurrentTelemetry ?? UpsTelemetry.CreateDefault() with { State = changed.State };
            tooltipSink.Update(TooltipMessage.FromTelemetry(telemetry, resolveIconMode(), _availableUpdateVersion));
        });

        _updateSubscription = eventBus.Subscribe<AppUpdateStatusChanged>(changed =>
        {
            bool hasUpdate = changed.State.Status is AppUpdateStatus.UpdateAvailable or AppUpdateStatus.ReadyToInstall &&
                             !string.IsNullOrWhiteSpace(changed.State.AvailableRelease?.Version);
            _availableUpdateVersion = hasUpdate ? changed.State.AvailableRelease?.Version : null;

            if (lifecycle.CurrentTelemetry is { } current)
            {
                tooltipSink.Update(TooltipMessage.FromTelemetry(current, resolveIconMode(), _availableUpdateVersion));
            }
        });
    }

    public void Dispose()
    {
        _telemetrySubscription.Dispose();
        _statusSubscription.Dispose();
        _updateSubscription.Dispose();
    }
}
