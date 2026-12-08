using System.Globalization;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Dialogs;

internal static class ExitDialogLocalizationProvider
{
    public static ExitDialogCopy GetCopy(CultureInfo? culture = null)
    {
        bool isSpanish = UiLocalizationCatalog.IsSpanish(culture);

        return isSpanish
            ? new ExitDialogCopy(
                LocalizationConstants.ExitTitleEs,
                LocalizationConstants.ExitBodyEs,
                LocalizationConstants.ExitPauseLabelEs,
                LocalizationConstants.ExitPauseHelpEs,
                LocalizationConstants.ExitCloseLabelEs,
                LocalizationConstants.ExitCloseHelpEs,
                LocalizationConstants.ExitCancelEs)
            : new ExitDialogCopy(
                LocalizationConstants.ExitTitleEn,
                LocalizationConstants.ExitBodyEn,
                LocalizationConstants.ExitPauseLabelEn,
                LocalizationConstants.ExitPauseHelpEn,
                LocalizationConstants.ExitCloseLabelEn,
                LocalizationConstants.ExitCloseHelpEn,
                LocalizationConstants.ExitCancelEn);
    }
}
