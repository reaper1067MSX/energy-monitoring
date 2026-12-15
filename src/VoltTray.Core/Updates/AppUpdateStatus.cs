namespace VoltTray.Core.Updates;

/// <summary>
/// Lifecycle states of an automatic application update check and installation.
/// </summary>
public enum AppUpdateStatus
{
    Idle = 0,
    Checking = 1,
    UpToDate = 2,
    UpdateAvailable = 3,
    Downloading = 4,
    ReadyToInstall = 5,
    Error = 6,
    UnsupportedEnvironment = 7
}
