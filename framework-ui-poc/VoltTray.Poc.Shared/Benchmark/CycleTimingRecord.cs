namespace VoltTray.Poc.Shared.Benchmark;

public sealed record CycleTimingRecord(
    int CycleIndex,
    double OpenMs,
    double TabSwitchMs,
    double TooltipHoverMs,
    double ThemeToggleMs,
    double CloseMs);
