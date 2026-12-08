using System.Globalization;
using Avalonia;
using Avalonia.Threading;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Primitives;
using Windows.Win32;

namespace VoltTray.UI.Tray;

internal sealed class AvaloniaContextMenuView : IContextMenuView
{
    private readonly IThemeResourceCoordinator _resourceCoordinator;
    private readonly IScreenPlacementProvider _placementProvider;
    private readonly Func<CultureInfo> _cultureProvider;
    private readonly bool _enableNativeMenu;
    private ContextMenuWindow? _activeWindow;

    public AvaloniaContextMenuView(
        IThemeResourceCoordinator resourceCoordinator,
        IScreenPlacementProvider? placementProvider = null,
        Func<CultureInfo>? cultureProvider = null,
        bool enableNativeMenu = false)
    {
        _resourceCoordinator = resourceCoordinator ?? throw new ArgumentNullException(nameof(resourceCoordinator));
        _placementProvider = placementProvider ?? new Win32ScreenPlacementProvider();
        _cultureProvider = cultureProvider ?? (() => UiLocalizationCatalog.ResolvePreferredCulture());
        _enableNativeMenu = enableNativeMenu;
    }

    public Func<ContextMenuState, ContextMenuAction>? MockMenuHandler { get; set; }

    public ContextMenuAction Show(ContextMenuState state, nint ownerHandle = 0)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (MockMenuHandler != null)
        {
            return MockMenuHandler(state);
        }

        if (!_enableNativeMenu)
        {
            return ContextMenuAction.None;
        }

        return Dispatcher.UIThread.CheckAccess()
            ? ShowCoreModal(state)
            : Dispatcher.UIThread.Invoke(() => ShowCoreModal(state));
    }

    public void ShowAsync(ContextMenuState state, Action<ContextMenuAction> onActionSelected, nint ownerHandle = 0)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(onActionSelected);

        if (MockMenuHandler != null)
        {
            onActionSelected(MockMenuHandler(state));
            return;
        }

        if (!_enableNativeMenu)
        {
            onActionSelected(ContextMenuAction.None);
            return;
        }

        Dispatcher.UIThread.Post(() => ShowCoreAsync(state, onActionSelected));
    }

    internal ContextMenuWindow CreateWindow(ContextMenuState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        UITheme theme = state.IsDarkTheme ? UITheme.Dark : UITheme.Light;
        if (Application.Current is Application app)
        {
            _resourceCoordinator.EnsureLoaded(app, theme);
        }

        ContextMenuCopy copy = ContextMenuCopy.FromState(state, _cultureProvider());
        return new ContextMenuWindow(copy);
    }

    private ContextMenuAction ShowCoreModal(ContextMenuState state)
    {
        ContextMenuWindow window = PrepareWindow(state);
        var frame = new DispatcherFrame();
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeWindow, window))
            {
                _activeWindow = null;
            }

            frame.Continue = false;
        };

        window.Show();
        PositionNearCursor(window);
        window.Activate();
        Dispatcher.UIThread.PushFrame(frame);
        return window.SelectedAction;
    }

    private void ShowCoreAsync(ContextMenuState state, Action<ContextMenuAction> onActionSelected)
    {
        ContextMenuWindow window = PrepareWindow(state);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeWindow, window))
            {
                _activeWindow = null;
            }

            onActionSelected(window.SelectedAction);
        };

        window.Show();
        PositionNearCursor(window);
        window.Activate();
    }

    private ContextMenuWindow PrepareWindow(ContextMenuState state)
    {
        _activeWindow?.Close();
        ContextMenuWindow window = CreateWindow(state);
        _activeWindow = window;
        return window;
    }

    private void PositionNearCursor(ContextMenuWindow window)
    {
        if (!PInvoke.GetCursorPos(out System.Drawing.Point cursor))
        {
            return;
        }

        var cursorAnchor = new ViewRect(cursor.X, cursor.Y, cursor.X + 1, cursor.Y + 1);
        (ViewRect workArea, TaskbarEdge edge) = _placementProvider.GetWorkAreaForAnchor(cursorAnchor);
        double renderScale = window.DesktopScaling > 0 ? window.DesktopScaling : 1.0;

        double estimatedHeightDips = (LayoutTokens.MenuItemHeight * Win32UiConstants.ContextMenuRowCount) + Win32UiConstants.ContextMenuChromeHeightPx;
        if (window.ClientSize.Height <= 0)
        {
            window.Measure(new Size(LayoutTokens.MenuWidth, double.PositiveInfinity));
        }

        double heightDips = window.ClientSize.Height > 0
            ? window.ClientSize.Height
            : (window.DesiredSize.Height > 0 ? window.DesiredSize.Height : estimatedHeightDips);

        ViewRect bounds = PopoverPlacementCalculator.CalculateScaled(
            cursorAnchor,
            edge,
            workArea,
            LayoutTokens.MenuWidth,
            heightDips,
            renderScale);

        window.Position = new PixelPoint(bounds.Left, bounds.Top);
    }
}
