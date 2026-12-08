using VoltTray.UI.Tokens;

namespace VoltTray.UI.Settings;

internal sealed record SettingsCopyRecord(
    string Title,
    string SectionDevice,
    string ModelLabel,
    string ModelRestartNotice,
    string PollingLabel,
    string TestConnection,
    string TestingConnection,
    string SectionSafety,
    string AutoShutdownLabel,
    string CriticalBatteryLabel,
    string WarningSecondsLabel,
    string SectionAppearance,
    string ThemeLabel,
    string ThemeAuto,
    string ThemeDark,
    string ThemeLight,
    string IconModeLabel,
    string IconModeLarge,
    string IconModeShort,
    string TaskbarLinkLabel,
    string SectionBehavior,
    string StartWithWindowsLabel,
    string AutoMuteOvernightLabel,
    string ResetDefaults,
    string Cancel,
    string SaveChanges,
    string SaveErrorFallback,
    string TestUnavailable,
    string HidChipLabel = LocalizationConstants.SettingsHidChipLabel);
