using VoltTray.Core.Safety;
using VoltTray.UI.Models;

namespace VoltTray.UI.Dialogs;

public sealed record CriticalAlertContext(
    PreShutdownWarningState Warning,
    UITheme Theme,
    double InputVoltageAc,
    int BatteryPercentage,
    int LoadPercentage,
    int ActiveLoadWatts,
    bool IsDryRun = false);
