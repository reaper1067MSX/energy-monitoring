namespace VoltTray.UI.Dialogs;

internal sealed record CriticalAlertCopyRecord(
    string Title,
    string Subtitle,
    string ChipFormat,
    string InputAcLabel,
    string BatteryLabel,
    string ActiveLoadLabel,
    string PostponeLabel,
    string ShutdownNowLabel,
    string DryRunTitle,
    string DryRunSubtitle,
    string DryRunActionLabel);
