using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record PopoverLoadState(
    int LoadPercentage,
    string LoadPercentageText,
    string ActiveLoadWattsText,
    string ActiveLoadCeilingText,
    MetricSeverity LoadSeverity,
    string FreeWattsText,
    MetricSeverity FreeWattsSeverity,
    string SessionMaxWattsText,
    MetricSeverity SessionMaxSeverity,
    string TodayUsageText,
    MetricSeverity TodayUsageSeverity);
