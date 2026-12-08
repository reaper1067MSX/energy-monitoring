using VoltTray.UI.Tokens;

namespace VoltTray.UI.Dialogs;

public sealed record ExitDialogCopy(
    string Title,
    string Body,
    string PauseLabel,
    string PauseHelp,
    string CloseLabel,
    string CloseHelp,
    string CancelLabel,
    string KeepRunningLabel = LocalizationConstants.ExitKeepRunningEn,
    string ExitConfirmLabel = LocalizationConstants.ExitConfirmActionEn,
    string CurrentStateHeader = LocalizationConstants.ExitCurrentStateLabelEn,
    string? UpsStateSummary = null)
{
    public bool HasUpsStateSummary => !string.IsNullOrWhiteSpace(UpsStateSummary);
}
