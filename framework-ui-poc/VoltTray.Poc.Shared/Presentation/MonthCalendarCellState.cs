using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record MonthCalendarCellState(
    int Day,
    DateOnly Date,
    int Row,
    int Column,
    bool IsCurrentMonth,
    bool IsPcOff,
    double EnergyKwh,
    int OutageCount,
    MetricSeverity Severity,
    string TooltipText);
