using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record PopoverGridState(
    string InputVoltageText,
    string OutputVoltageText,
    string FrequencyText,
    string RegulationModeText,
    string AcRangeText,
    string EventsText,
    MetricSeverity EventsSeverity,
    string? FaultReferenceText,
    string? TemperatureText);
