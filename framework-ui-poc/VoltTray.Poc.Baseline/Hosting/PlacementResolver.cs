using VoltTray.UI.Models;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tray;

namespace VoltTray.Poc.Baseline.Hosting;

internal static class PlacementResolver
{
    public static (ViewRect IconRect, ViewRect WorkArea, TaskbarEdge Edge) Resolve(
        ITrayIconView trayIcon,
        IScreenPlacementProvider placementProvider)
    {
        ArgumentNullException.ThrowIfNull(trayIcon);
        ArgumentNullException.ThrowIfNull(placementProvider);

        ViewRect? iconRect = trayIcon.TryGetIconRect();
        (ViewRect workArea, TaskbarEdge edge) = placementProvider.GetWorkAreaForAnchor(iconRect ?? default);

        ViewRect resolvedAnchor = iconRect ?? CreateFallbackAnchor(workArea, edge);
        return (resolvedAnchor, workArea, edge);
    }

    private static ViewRect CreateFallbackAnchor(ViewRect workArea, TaskbarEdge edge)
    {
        const int anchorWidth = 32;
        const int anchorHeight = 32;
        int margin = LayoutTokens.PopoverEdgeMarginPx;

        return edge switch
        {
            TaskbarEdge.Top => new ViewRect(workArea.Right - anchorWidth - margin, workArea.Top, workArea.Right - margin, workArea.Top + anchorHeight),
            TaskbarEdge.Left => new ViewRect(workArea.Left, workArea.Bottom - anchorHeight - margin, workArea.Left + anchorWidth, workArea.Bottom - margin),
            TaskbarEdge.Right => new ViewRect(workArea.Right - anchorWidth, workArea.Bottom - anchorHeight - margin, workArea.Right, workArea.Bottom - margin),
            _ => new ViewRect(workArea.Right - anchorWidth - margin, workArea.Bottom - anchorHeight, workArea.Right - margin, workArea.Bottom)
        };
    }
}
