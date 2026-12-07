namespace VoltTray.Core.Safety;

public interface ITrayBalloonPort
{
    void ShowBalloon(string title, string message, NotificationSeverity severity);
}
