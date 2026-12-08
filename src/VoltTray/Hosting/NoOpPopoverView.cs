using VoltTray.Core.Telemetry;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;

namespace VoltTray.Hosting;

internal sealed class NoOpPopoverView : IPopoverView
{
    public bool IsVisible => false;
    public UITheme CurrentTheme => UITheme.Dark;

    public event Action? OnSelfTestRequested { add { } remove { } }
    public event Action? OnToggleBeeperRequested { add { } remove { } }

    public void Show(UpsTelemetry telemetry, UITheme theme, ViewRect iconRect, TaskbarEdge edge, ViewRect workArea)
    {
    }

    public void Hide()
    {
    }

    public void Dispose()
    {
    }
}
