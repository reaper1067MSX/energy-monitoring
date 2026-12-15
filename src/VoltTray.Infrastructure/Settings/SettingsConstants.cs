namespace VoltTray.Infrastructure.Settings;

internal static class SettingsConstants
{
    public const string AppFolderName = "VoltTray";
    public const string SettingsFileName = "settings.json";
    public const string SettingsTempSuffix = ".tmp";
    public const string LargeIconModeKey = "large";
    public const string ShortIconModeKey = "short";
    public const string AutoThemeKey = "auto";
    public const string DarkThemeKey = "dark";
    public const string LightThemeKey = "light";
    public const string StableUpdateChannelKey = "stable";
    public const string BetaUpdateChannelKey = "beta";
    public const int MinPollingIntervalMs = 500;
    public const int MaxPollingIntervalMs = 30000;
    public const int MinPreShutdownWarningSeconds = 0;
    public const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string RunValueName = "VoltTray";
    public const string StartupValidationErrorCode = "settings.startup_invalid_path";
    public const string StartupRegistrationErrorCode = "settings.startup_registration_failed";
    public const string StartupInvalidPathMessage = "Executable path is required to enable Windows startup registration.";
    public const string StartupFailureDiagnosticPrefix = "WindowsStartupRegistrationPort.SetEnabled failed: ";
    public const string StartupReadFailureDiagnosticPrefix = "WindowsStartupRegistrationPort.IsEnabled failed: ";
}
