namespace VoltTray.UI.Tray;

public interface IContextMenuView
{
    ContextMenuAction Show(ContextMenuState state, nint ownerHandle = 0);

    void ShowAsync(ContextMenuState state, Action<ContextMenuAction> onActionSelected, nint ownerHandle = 0)
        => onActionSelected(Show(state, ownerHandle));
}
