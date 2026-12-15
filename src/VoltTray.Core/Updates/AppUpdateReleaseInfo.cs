namespace VoltTray.Core.Updates;

/// <summary>
/// Metadata describing an available application release.
/// </summary>
public sealed record AppUpdateReleaseInfo(
    string Version,
    UpdateChannel Channel,
    string? ReleaseNotesUrl = null,
    DateTimeOffset? PublishedAt = null);
