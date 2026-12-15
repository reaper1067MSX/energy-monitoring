namespace VoltTray.Infrastructure.Updates;

internal static class UpdatesConstants
{
    public const string GitHubRepoUrl = "https://github.com/reaper1067MSX/energy-monitoring";
    public const string PackId = "VoltTray.App";
    public const int StartupCheckDelayMs = 15_000;
    public const int CheckIntervalHours = 24;
    public const string DefaultFallbackVersion = "1.0.0";
    public const string InnoUninstallerFileName = "unins000.exe";
    public const string InnoSilentUninstallArgs = "/VERYSILENT /NORESTART";
    public const string LegacyInstallSubfolder = "VoltTray";
    public const int InnoUninstallTimeoutMs = 15_000;
    public const string CheckFailedErrorCode = "updates.check_failed";
    public const string DownloadFailedErrorCode = "updates.download_failed";
    public const string ApplyFailedErrorCode = "updates.apply_failed";
    public const string NoDownloadedUpdateMessage = "No downloaded update is ready to install.";
    public const string NoDiscoveredUpdateMessage = "No available update has been discovered to download.";
    public const string ReleaseNotesTagBaseUrl = "https://github.com/reaper1067MSX/energy-monitoring/releases/tag/v";
}
