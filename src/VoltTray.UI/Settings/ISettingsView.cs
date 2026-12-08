namespace VoltTray.UI.Settings;

public interface ISettingsView : IDisposable
{
    bool IsOpen { get; }

    void Show(SettingsRequestContext context);
    void Close();
}
