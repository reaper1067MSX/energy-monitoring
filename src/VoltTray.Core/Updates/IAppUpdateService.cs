using VoltTray.Shared;

namespace VoltTray.Core.Updates;

/// <summary>
/// Application update port for checking, downloading, and applying releases.
/// </summary>
public interface IAppUpdateService : IDisposable
{
    /// <summary>
    /// Current observable update state.
    /// </summary>
    AppUpdateState CurrentState { get; }

    /// <summary>
    /// Raised whenever <see cref="CurrentState"/> transitions.
    /// </summary>
    event Action<AppUpdateState>? StateChanged;

    /// <summary>
    /// Checks the configured release channel for a newer version.
    /// </summary>
    Task<Result<AppUpdateState>> CheckForUpdatesAsync(
        UpdateChannel channel,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads the currently discovered update package.
    /// </summary>
    Task<Result<AppUpdateState>> DownloadUpdateAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies the downloaded update and restarts the application.
    /// </summary>
    Result ApplyAndRestart();
}
