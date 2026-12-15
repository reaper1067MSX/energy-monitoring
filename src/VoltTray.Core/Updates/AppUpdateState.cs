namespace VoltTray.Core.Updates;

/// <summary>
/// Immutable snapshot of the current update service state.
/// </summary>
public sealed record AppUpdateState(
    AppUpdateStatus Status,
    string CurrentVersion,
    AppUpdateReleaseInfo? AvailableRelease = null,
    int DownloadProgressPercent = 0,
    string? ErrorMessage = null,
    DateTimeOffset? LastCheckedAt = null);
