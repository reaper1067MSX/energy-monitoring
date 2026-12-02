namespace VoltTray.Poc.Shared.Telemetry;

public sealed record PowerOutageEvent(
    DateTimeOffset StartedAt,
    int DurationSeconds,
    double MinBatteryVoltageDc,
    int PreEventAvrCount);
