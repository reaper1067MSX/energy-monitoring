using Avalonia.Controls;

namespace VoltTray.UI.Dialogs;

internal sealed partial class CriticalShutdownAlertWindow : Window
{
    private CriticalAlertViewModel? _attachedViewModel;

    public CriticalShutdownAlertWindow()
    {
        InitializeComponent();
    }

    internal void AttachViewModel(CriticalAlertViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _attachedViewModel = viewModel;
        DataContext = viewModel;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        PostponeButton.Focus();
    }

    protected override void OnClosed(EventArgs e)
    {
        _attachedViewModel = null;
        DataContext = null;
        base.OnClosed(e);
    }
}
