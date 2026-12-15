using System.Reflection;
using Velopack;
using Velopack.Sources;
using VoltTray.Core.Updates;
using VoltTray.Shared;

namespace VoltTray.Infrastructure.Updates;

/// <summary>
/// Velopack-backed update service using lazy <see cref="UpdateManager"/> instances
/// so standby memory stays under the 25 MB SLA.
/// </summary>
internal sealed class VelopackAppUpdateService : IAppUpdateService
{
    private readonly object _syncLock = new();
    private readonly string _currentVersion;
    private UpdateInfo? _pendingUpdateInfo;
    private UpdateChannel _pendingChannel = UpdateChannel.Stable;
    private bool _isDownloaded;
    private bool _isDisposed;

    public VelopackAppUpdateService()
    {
        _currentVersion = ResolveEntryVersion();
        CurrentState = new AppUpdateState(AppUpdateStatus.Idle, _currentVersion);
    }

    public AppUpdateState CurrentState { get; private set; }

    public event Action<AppUpdateState>? StateChanged;

    public async Task<Result<AppUpdateState>> CheckForUpdatesAsync(
        UpdateChannel channel,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            if (!TryCreateInstalledManager(channel, out UpdateManager? manager, out string currentVer) || manager is null)
            {
                var unsupported = new AppUpdateState(
                    AppUpdateStatus.UnsupportedEnvironment,
                    currentVer,
                    LastCheckedAt: DateTimeOffset.UtcNow);
                PublishState(unsupported);
                return Result<AppUpdateState>.Success(unsupported);
            }

            PublishState(new AppUpdateState(
                AppUpdateStatus.Checking,
                currentVer,
                LastCheckedAt: CurrentState.LastCheckedAt));

            UpdateInfo? updateInfo = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            if (updateInfo == null)
            {
                lock (_syncLock)
                {
                    _pendingUpdateInfo = null;
                    _isDownloaded = false;
                }

                var upToDate = new AppUpdateState(
                    AppUpdateStatus.UpToDate,
                    currentVer,
                    LastCheckedAt: DateTimeOffset.UtcNow);
                PublishState(upToDate);
                return Result<AppUpdateState>.Success(upToDate);
            }

            string targetVersion = updateInfo.TargetFullRelease.Version.ToString();
            var release = new AppUpdateReleaseInfo(
                Version: targetVersion,
                Channel: channel,
                ReleaseNotesUrl: UpdatesConstants.ReleaseNotesTagBaseUrl + targetVersion);

            lock (_syncLock)
            {
                _pendingUpdateInfo = updateInfo;
                _pendingChannel = channel;
                _isDownloaded = false;
            }

            var available = new AppUpdateState(
                AppUpdateStatus.UpdateAvailable,
                currentVer,
                AvailableRelease: release,
                LastCheckedAt: DateTimeOffset.UtcNow);
            PublishState(available);
            return Result<AppUpdateState>.Success(available);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var errorState = new AppUpdateState(
                AppUpdateStatus.Error,
                CurrentState.CurrentVersion,
                ErrorMessage: ex.Message,
                LastCheckedAt: DateTimeOffset.UtcNow);
            PublishState(errorState);
            return Result<AppUpdateState>.Failure(
                new DomainError(UpdatesConstants.CheckFailedErrorCode, ex.Message, ErrorCategory.UnexpectedSystem, IsTransient: true));
        }
    }

    public async Task<Result<AppUpdateState>> DownloadUpdateAsync(CancellationToken cancellationToken = default)
    {
        UpdateInfo? updateInfo;
        UpdateChannel channel;
        lock (_syncLock)
        {
            updateInfo = _pendingUpdateInfo;
            channel = _pendingChannel;
        }

        if (updateInfo == null)
        {
            return Result<AppUpdateState>.Failure(
                new DomainError(UpdatesConstants.DownloadFailedErrorCode, UpdatesConstants.NoDiscoveredUpdateMessage, ErrorCategory.Validation));
        }

        try
        {
            var manager = CreateManager(channel);
            string currentVer = manager.CurrentVersion?.ToString() ?? _currentVersion;
            AppUpdateReleaseInfo? release = CurrentState.AvailableRelease;

            PublishState(new AppUpdateState(
                AppUpdateStatus.Downloading,
                currentVer,
                AvailableRelease: release,
                DownloadProgressPercent: 0,
                LastCheckedAt: CurrentState.LastCheckedAt));

            await manager.DownloadUpdatesAsync(
                updateInfo,
                progress => PublishState(new AppUpdateState(
                    AppUpdateStatus.Downloading,
                    currentVer,
                    AvailableRelease: release,
                    DownloadProgressPercent: Math.Clamp(progress, 0, 100),
                    LastCheckedAt: CurrentState.LastCheckedAt)),
                cancellationToken).ConfigureAwait(false);

            lock (_syncLock)
            {
                _isDownloaded = true;
            }

            var ready = new AppUpdateState(
                AppUpdateStatus.ReadyToInstall,
                currentVer,
                AvailableRelease: release,
                DownloadProgressPercent: 100,
                LastCheckedAt: CurrentState.LastCheckedAt);
            PublishState(ready);
            return Result<AppUpdateState>.Success(ready);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var errorState = new AppUpdateState(
                AppUpdateStatus.Error,
                CurrentState.CurrentVersion,
                AvailableRelease: CurrentState.AvailableRelease,
                ErrorMessage: ex.Message,
                LastCheckedAt: CurrentState.LastCheckedAt);
            PublishState(errorState);
            return Result<AppUpdateState>.Failure(
                new DomainError(UpdatesConstants.DownloadFailedErrorCode, ex.Message, ErrorCategory.UnexpectedSystem, IsTransient: true));
        }
    }

    public Result ApplyAndRestart()
    {
        UpdateInfo? updateInfo;
        UpdateChannel channel;
        bool isDownloaded;
        lock (_syncLock)
        {
            updateInfo = _pendingUpdateInfo;
            channel = _pendingChannel;
            isDownloaded = _isDownloaded;
        }

        if (updateInfo == null || !isDownloaded)
        {
            return Result.Failure(
                new DomainError(UpdatesConstants.ApplyFailedErrorCode, UpdatesConstants.NoDownloadedUpdateMessage, ErrorCategory.Validation));
        }

        try
        {
            var manager = CreateManager(channel);
            manager.ApplyUpdatesAndRestart(updateInfo);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure(
                new DomainError(UpdatesConstants.ApplyFailedErrorCode, ex.Message, ErrorCategory.UnexpectedSystem));
        }
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            _isDisposed = true;
            _pendingUpdateInfo = null;
            _isDownloaded = false;
        }
    }

    private bool TryCreateInstalledManager(UpdateChannel channel, out UpdateManager? manager, out string currentVersion)
    {
        try
        {
            var candidate = CreateManager(channel);
            currentVersion = candidate.CurrentVersion?.ToString() ?? _currentVersion;
            if (!candidate.IsInstalled)
            {
                manager = null;
                return false;
            }

            manager = candidate;
            return true;
        }
        catch (Exception)
        {
            manager = null;
            currentVersion = _currentVersion;
            return false;
        }
    }

    private static UpdateManager CreateManager(UpdateChannel channel) =>
        new(new GithubSource(UpdatesConstants.GitHubRepoUrl, null, channel == UpdateChannel.Beta));

    private void PublishState(AppUpdateState state)
    {
        lock (_syncLock)
        {
            if (_isDisposed)
            {
                return;
            }

            CurrentState = state;
        }

        StateChanged?.Invoke(state);
    }

    private static string ResolveEntryVersion()
    {
        Version? version = Assembly.GetEntryAssembly()?.GetName().Version;
        return version is not null
            ? $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}"
            : UpdatesConstants.DefaultFallbackVersion;
    }
}
