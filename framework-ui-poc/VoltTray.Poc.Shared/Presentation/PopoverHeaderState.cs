using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Presentation;

public sealed record PopoverHeaderState(
    string Title,
    string Emblem,
    string BankSubtitle,
    string StatusLabel,
    UpsOperationalState State,
    string ChipBackgroundHex,
    string ChipForegroundHex);
