using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record OutageRowState(
    string TitleText,
    string DetailText,
    MetricSeverity Severity);
