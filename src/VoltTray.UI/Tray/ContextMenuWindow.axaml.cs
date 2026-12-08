using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace VoltTray.UI.Tray;

internal sealed partial class ContextMenuWindow : Window
{
    private bool _isClosing;

    public ContextMenuWindow()
        : this(ContextMenuCopy.FromState(new ContextMenuState(false, false, false)))
    {
    }

    internal ContextMenuWindow(ContextMenuCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        InitializeComponent();
        DataContext = copy;
        Deactivated += HandleDeactivated;
    }

    public ContextMenuAction SelectedAction { get; private set; } = ContextMenuAction.None;

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        OpenButton.Focus();
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosing = true;
        Deactivated -= HandleDeactivated;
        base.OnClosed(e);
    }

    private void HandleDeactivated(object? sender, EventArgs e)
        => CloseWithAction(SelectedAction);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseWithAction(ContextMenuAction.None);
        }
    }

    private void OnOpenClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.Open);

    private void OnUsbMonitoringClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.ToggleUsbMonitoring);

    private void OnBatteryTestClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.BatteryTest);

    private void OnMuteAlarmClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.ToggleBeeper);

    private void OnDarkModeClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.ToggleTheme);

    private void OnCompactIconClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.ToggleIconMode);

    private void OnSettingsClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.Settings);

    private void OnExitClicked(object? sender, RoutedEventArgs e)
        => CloseWithAction(ContextMenuAction.Exit);

    private void CloseWithAction(ContextMenuAction action)
    {
        if (_isClosing)
        {
            return;
        }

        _isClosing = true;
        SelectedAction = action;
        Close();
    }
}
