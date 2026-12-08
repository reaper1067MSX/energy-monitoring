using VoltTray.Core.Events;
using VoltTray.Core.Telemetry;

namespace VoltTray.Subscribers;

/// <summary>
/// Application-layer Pub/Sub consumer pushing domain telemetry updates to the UI-agnostic tooltip sink.
/// </summary>
public sealed class TooltipSubscriber : IDisposable
{
    private readonly IDisposable _telemetrySubscription;
    private readonly IDisposable _statusSubscription;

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
            tooltipSink.Update(TooltipMessage.FromTelemetry(received.Telemetry, resolveIconMode())));

        _statusSubscription = eventBus.Subscribe<MonitoringStatusChanged>(changed =>
        {
            UpsTelemetry telemetry = lifecycle.CurrentTelemetry ?? UpsTelemetry.CreateDefault() with { State = changed.State };
            tooltipSink.Update(TooltipMessage.FromTelemetry(telemetry, resolveIconMode()));
        });
    }

    public void Dispose()
    {
        _telemetrySubscription.Dispose();
        _statusSubscription.Dispose();
    }
}
