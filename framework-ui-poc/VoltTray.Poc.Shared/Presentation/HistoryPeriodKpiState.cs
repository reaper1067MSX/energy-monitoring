using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record HistoryPeriodKpiState(
    string TotalKwhText,
    MetricSeverity TotalKwhSeverity,
    string AvgPerDayText,
    MetricSeverity AvgPerDaySeverity,
    string AvrFixesText,
    MetricSeverity AvrFixesSeverity,
    string OutagesText,
    MetricSeverity OutagesSeverity);
