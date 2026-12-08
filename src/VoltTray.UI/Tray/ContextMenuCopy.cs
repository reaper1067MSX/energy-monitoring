using System.Globalization;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Tray;

internal sealed record ContextMenuCopy(
    string WindowTitle,
    string OpenLabel,
    string UsbMonitoringLabel,
    string BatteryTestLabel,
    string MuteAlarmLabel,
    string DarkModeLabel,
    string CompactIconLabel,
    string SettingsLabel,
    string ExitLabel,
    bool IsUsbMonitoringChecked,
    bool IsBatteryTestEnabled,
    bool IsBeeperMuted,
    bool IsDarkTheme,
    bool IsCompactIconMode)
{
    public static ContextMenuCopy FromState(ContextMenuState state, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        bool isSpanish = UiLocalizationCatalog.IsSpanish(culture);
        return new ContextMenuCopy(
            WindowTitle: LocalizationConstants.CardDefaultTitle,
            OpenLabel: isSpanish ? LocalizationConstants.MenuOpenEs : LocalizationConstants.MenuOpenEn,
            UsbMonitoringLabel: isSpanish ? LocalizationConstants.MenuUsbMonitoringEs : LocalizationConstants.MenuUsbMonitoringEn,
            BatteryTestLabel: isSpanish ? LocalizationConstants.MenuBatteryTestEs : LocalizationConstants.MenuBatteryTestEn,
            MuteAlarmLabel: isSpanish ? LocalizationConstants.MenuMuteAlarmEs : LocalizationConstants.MenuMuteAlarmEn,
            DarkModeLabel: isSpanish ? LocalizationConstants.MenuDarkModeEs : LocalizationConstants.MenuDarkModeEn,
            CompactIconLabel: isSpanish ? LocalizationConstants.MenuCompactIconEs : LocalizationConstants.MenuCompactIconEn,
            SettingsLabel: isSpanish ? LocalizationConstants.MenuSettingsEs : LocalizationConstants.MenuSettingsEn,
            ExitLabel: isSpanish ? LocalizationConstants.MenuExitEs : LocalizationConstants.MenuExitEn,
            IsUsbMonitoringChecked: !state.IsPaused,
            IsBatteryTestEnabled: !state.IsTestInProgress,
            IsBeeperMuted: state.IsBeeperMuted,
            IsDarkTheme: state.IsDarkTheme,
            IsCompactIconMode: state.IsCompactIconMode);
    }
}
