using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record PopoverBatteryState(
    string BatteryVoltageText,
    string BatteryPercentageText,
    int BatteryPercentage,
    string RuntimeText,
    string ChargeStageText,
    MetricSeverity ChargeStageSeverity,
    string Cell1Text,
    string Cell2Text,
    string CellsSummaryText,
    string BankEnergyWhText);
