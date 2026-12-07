using VoltTray.Core.Safety;

namespace VoltTray.Infrastructure.OS;

internal interface INativeToastDispatcher
{
    void ShowToast(string title, string message, NotificationSeverity severity);
}
