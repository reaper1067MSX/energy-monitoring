using System.Globalization;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Dialogs;

internal static class CriticalAlertLocalizationProvider
{
    public static CriticalAlertCopyRecord GetCopy(CultureInfo? culture = null)
    {
        bool isSpanish = UiLocalizationCatalog.IsSpanish(culture);

        return isSpanish
            ? new CriticalAlertCopyRecord(
                LocalizationConstants.CriticalAlertTitleEs,
                LocalizationConstants.CriticalAlertSubtitleEs,
                LocalizationConstants.CriticalAlertChipFormatEs,
                LocalizationConstants.CriticalAlertInputAcLabelEs,
                LocalizationConstants.CriticalAlertBatteryLabelEs,
                LocalizationConstants.CriticalAlertLoadLabelEs,
                LocalizationConstants.CriticalAlertPostponeEs,
                LocalizationConstants.CriticalAlertShutdownNowEs,
                LocalizationConstants.CriticalAlertDryRunTitleEs,
                LocalizationConstants.CriticalAlertDryRunSubtitleEs,
                LocalizationConstants.CriticalAlertDryRunActionEs)
            : new CriticalAlertCopyRecord(
                LocalizationConstants.CriticalAlertTitleEn,
                LocalizationConstants.CriticalAlertSubtitleEn,
                LocalizationConstants.CriticalAlertChipFormatEn,
                LocalizationConstants.CriticalAlertInputAcLabelEn,
                LocalizationConstants.CriticalAlertBatteryLabelEn,
                LocalizationConstants.CriticalAlertLoadLabelEn,
                LocalizationConstants.CriticalAlertPostponeEn,
                LocalizationConstants.CriticalAlertShutdownNowEn,
                LocalizationConstants.CriticalAlertDryRunTitleEn,
                LocalizationConstants.CriticalAlertDryRunSubtitleEn,
                LocalizationConstants.CriticalAlertDryRunActionEn);
    }
}
