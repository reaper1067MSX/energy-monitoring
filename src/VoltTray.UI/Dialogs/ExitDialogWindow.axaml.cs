using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using VoltTray.UI.Models;

namespace VoltTray.UI.Dialogs;

internal sealed partial class ExitDialogWindow : Window
{
    public ExitDialogWindow()
        : this(ExitDialogLocalizationProvider.GetCopy())
    {
    }

    internal ExitDialogWindow(ExitDialogCopy copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        InitializeComponent();
        DataContext = copy;
    }

    public ExitDialogResult Result { get; private set; } = ExitDialogResult.Cancel;

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        KeepRunningButton.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Result = ExitDialogResult.Cancel;
            Close();
        }
    }

    private void OnPauseClicked(object? sender, RoutedEventArgs e)
    {
        Result = ExitDialogResult.Pause;
        Close();
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Result = ExitDialogResult.Close;
        Close();
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Result = ExitDialogResult.Cancel;
        Close();
    }
}
