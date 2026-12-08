namespace VoltTray.UI.Dialogs;

public interface ICriticalAlertView : IDisposable
{
    bool IsVisible { get; }

    event Action? OnPostponeRequested;
    event Action? OnShutdownNowRequested;

    void UpdateWarning(CriticalAlertContext context);
    void Dismiss();
}
