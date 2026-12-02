namespace VoltTray.Poc.Shared.Presentation;

public sealed record PopoverActionDockState(
    string SelfTestButtonLabel,
    string BeeperButtonLabel,
    bool IsTestInProgress,
    bool IsBeeperMuted);
