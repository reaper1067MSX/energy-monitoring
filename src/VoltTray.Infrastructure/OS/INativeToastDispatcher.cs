using VoltTray.Core.Safety;

namespace VoltTray.Infrastructure.OS;

internal interface INativeToastDispatcher
{
    event Action<string>? ToastActivated;
    void ShowToast(string title, string message, NotificationSeverity severity, NotificationKind kind = NotificationKind.Generic);
}
