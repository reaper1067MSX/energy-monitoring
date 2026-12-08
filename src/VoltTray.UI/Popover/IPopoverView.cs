using VoltTray.Core.History;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Models;

namespace VoltTray.UI.Popover;

public interface IPopoverView : IDisposable
{
    bool IsVisible { get; }
    UITheme CurrentTheme { get; }

    event Action? OnSelfTestRequested;
    event Action? OnToggleBeeperRequested;
    event Action? OnResumeMonitoringRequested { add { } remove { } }
    event Action? OnSettingsRequested { add { } remove { } }
    event Action? OnThemeToggleRequested { add { } remove { } }
    event Action? OnRetryUsbScanRequested { add { } remove { } }

    void Show(UpsTelemetry telemetry, UITheme theme, ViewRect iconRect, TaskbarEdge edge, ViewRect workArea);
    void Show(UpsTelemetry telemetry, UITheme theme, ViewRect iconRect, TaskbarEdge edge, ViewRect workArea, TelemetryHistorySnapshot? history)
        => Show(telemetry, theme, iconRect, edge, workArea);
    void Show(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect iconRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history,
        bool isDryRun,
        int? pausedMinutesRemaining = null)
        => Show(telemetry, theme, iconRect, edge, workArea, history);
    void Show(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect iconRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history,
        bool isDryRun,
        int? pausedMinutesRemaining,
        int? criticalShutdownPercentThreshold)
        => Show(telemetry, theme, iconRect, edge, workArea, history, isDryRun, pausedMinutesRemaining);
    void Hide();
}
