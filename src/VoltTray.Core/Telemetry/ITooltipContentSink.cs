namespace VoltTray.Core.Telemetry;

/// <summary>
/// UI-agnostic port receiving formatted tooltip updates from application/domain subscribers.
/// </summary>
public interface ITooltipContentSink
{
    TooltipMessage? CurrentMessage { get; }

    void Update(TooltipMessage message);
}
