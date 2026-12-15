using VoltTray.Core.Updates;

namespace VoltTray.Core.Events;

/// <summary>
/// Event published whenever the application update status changes.
/// </summary>
public sealed record AppUpdateStatusChanged(
    AppUpdateState State,
    DateTimeOffset Timestamp);
