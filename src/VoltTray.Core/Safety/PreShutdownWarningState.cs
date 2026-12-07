namespace VoltTray.Core.Safety;

public readonly record struct PreShutdownWarningState(
    bool IsActive,
    int SecondsRemaining,
    int TotalSeconds,
    string Reason,
    DateTimeOffset? ExpiresAtUtc = null);
