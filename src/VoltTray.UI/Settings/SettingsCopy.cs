using System.Globalization;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Settings;

internal sealed record SettingsCopy(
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
    string TestUnavailable)
{
    public static SettingsCopy FromCulture(CultureInfo? culture = null)
    {
        bool isSpanish = UiLocalizationCatalog.IsSpanish(culture);
        return new SettingsCopy(
            Title: isSpanish ? LocalizationConstants.SettingsTitleEs : LocalizationConstants.SettingsTitleEn,
            SectionDevice: isSpanish ? LocalizationConstants.SettingsSectionDeviceEs : LocalizationConstants.SettingsSectionDeviceEn,
            ModelLabel: isSpanish ? LocalizationConstants.SettingsModelLabelEs : LocalizationConstants.SettingsModelLabelEn,
            ModelRestartNotice: isSpanish ? LocalizationConstants.SettingsModelRestartNoticeEs : LocalizationConstants.SettingsModelRestartNoticeEn,
            PollingLabel: isSpanish ? LocalizationConstants.SettingsPollingLabelEs : LocalizationConstants.SettingsPollingLabelEn,
            TestConnection: isSpanish ? LocalizationConstants.SettingsTestConnectionEs : LocalizationConstants.SettingsTestConnectionEn,
            TestingConnection: isSpanish ? LocalizationConstants.SettingsTestingConnectionEs : LocalizationConstants.SettingsTestingConnectionEn,
            SectionSafety: isSpanish ? LocalizationConstants.SettingsSectionSafetyEs : LocalizationConstants.SettingsSectionSafetyEn,
            AutoShutdownLabel: isSpanish ? LocalizationConstants.SettingsAutoShutdownEs : LocalizationConstants.SettingsAutoShutdownEn,
            CriticalBatteryLabel: isSpanish ? LocalizationConstants.SettingsCriticalBatteryEs : LocalizationConstants.SettingsCriticalBatteryEn,
            WarningSecondsLabel: isSpanish ? LocalizationConstants.SettingsWarningSecondsEs : LocalizationConstants.SettingsWarningSecondsEn,
            SectionAppearance: isSpanish ? LocalizationConstants.SettingsSectionAppearanceEs : LocalizationConstants.SettingsSectionAppearanceEn,
            ThemeLabel: isSpanish ? LocalizationConstants.SettingsThemeLabelEs : LocalizationConstants.SettingsThemeLabelEn,
            ThemeAuto: isSpanish ? LocalizationConstants.SettingsThemeAutoEs : LocalizationConstants.SettingsThemeAutoEn,
            ThemeDark: isSpanish ? LocalizationConstants.SettingsThemeDarkEs : LocalizationConstants.SettingsThemeDarkEn,
            ThemeLight: isSpanish ? LocalizationConstants.SettingsThemeLightEs : LocalizationConstants.SettingsThemeLightEn,
            IconModeLabel: isSpanish ? LocalizationConstants.SettingsIconModeLabelEs : LocalizationConstants.SettingsIconModeLabelEn,
            IconModeLarge: isSpanish ? LocalizationConstants.SettingsIconModeLargeEs : LocalizationConstants.SettingsIconModeLargeEn,
            IconModeShort: isSpanish ? LocalizationConstants.SettingsIconModeShortEs : LocalizationConstants.SettingsIconModeShortEn,
            TaskbarLinkLabel: isSpanish ? LocalizationConstants.SettingsTaskbarLinkEs : LocalizationConstants.SettingsTaskbarLinkEn,
            SectionBehavior: isSpanish ? LocalizationConstants.SettingsSectionBehaviorEs : LocalizationConstants.SettingsSectionBehaviorEn,
            StartWithWindowsLabel: isSpanish ? LocalizationConstants.SettingsStartWithWindowsEs : LocalizationConstants.SettingsStartWithWindowsEn,
            AutoMuteOvernightLabel: isSpanish ? LocalizationConstants.SettingsAutoMuteOvernightEs : LocalizationConstants.SettingsAutoMuteOvernightEn,
            ResetDefaults: isSpanish ? LocalizationConstants.SettingsResetDefaultsEs : LocalizationConstants.SettingsResetDefaultsEn,
            Cancel: isSpanish ? LocalizationConstants.SettingsCancelEs : LocalizationConstants.SettingsCancelEn,
            SaveChanges: isSpanish ? LocalizationConstants.SettingsSaveEs : LocalizationConstants.SettingsSaveEn,
            SaveErrorFallback: isSpanish ? LocalizationConstants.SettingsSaveErrorFallbackEs : LocalizationConstants.SettingsSaveErrorFallbackEn,
            TestUnavailable: isSpanish ? LocalizationConstants.SettingsTestUnavailableEs : LocalizationConstants.SettingsTestUnavailableEn);
    }
}
