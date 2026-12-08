using Avalonia.Controls;
using Avalonia.Input;

namespace VoltTray.UI.Settings;

internal sealed partial class SettingsWindow : Window
{
    private SettingsViewModel? _attachedViewModel;

    public SettingsWindow()
    {
        InitializeComponent();
    }

    internal void AttachViewModel(SettingsViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        DetachViewModel();

        _attachedViewModel = viewModel;
        DataContext = viewModel;
        viewModel.CloseRequested += HandleCloseRequested;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        DetachViewModel();
        base.OnClosed(e);
    }

    private void HandleCloseRequested()
    {
        Close();
    }

    private void DetachViewModel()
    {
        if (_attachedViewModel is not null)
        {
            _attachedViewModel.CloseRequested -= HandleCloseRequested;
            _attachedViewModel = null;
        }

        DataContext = null;
    }
}
