using VoltTray.Core.Events;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.Shared;
using VoltTray.UI.Models;

namespace VoltTray;

public interface IHostLifecycle : IDisposable
{
    UpsTelemetry? CurrentTelemetry { get; }
    IEventBus EventBus { get; }
    ShutdownCoordinator ShutdownCoordinator { get; }
    Action? ExitAction { get; set; }
    bool IsPaused => false;
    bool AutoMuteOvernight { get => false; set { } }

    event Action? SettingsRequested { add { } remove { } }

    void Start(int intervalMs = ApplicationDefaults.DefaultPollingIntervalMs);
    void Stop();
    void UpdatePollingInterval(int intervalMs) { }
    void ApplyThemePreference(ThemePreference preference) { }
    void TogglePopoverFromTray(ViewRect? anchorOverride = null);
    void OpenContextMenuFromTray();
}
