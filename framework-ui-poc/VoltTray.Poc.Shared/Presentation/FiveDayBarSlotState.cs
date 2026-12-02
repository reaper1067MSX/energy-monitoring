using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record FiveDayBarSlotState(
    int Index,
    DateOnly Date,
    string DayLabel,
    double EnergyKwh,
    int PeakWatts,
    bool IsPcOff,
    MetricSeverity Severity,
    string ValueLabel,
    string TooltipText);
