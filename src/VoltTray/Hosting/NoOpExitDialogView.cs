using VoltTray.UI.Dialogs;
using VoltTray.UI.Models;

namespace VoltTray.Hosting;

internal sealed class NoOpExitDialogView : IExitDialogView
{
    public ExitDialogResult Show(UITheme theme, nint ownerHandle = 0) => ExitDialogResult.Cancel;
}
