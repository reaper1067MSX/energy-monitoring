using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using VoltTray.UI.Hosting;

namespace VoltTray.UI.Popover;

internal sealed partial class PopoverWindow : Window
{
    private ITransparencyStatusProvider? _transparencyProvider;
    private Action? _onEscapePressed;
    private AvaloniaPopoverViewModel? _attachedViewModel;

    public PopoverWindow()
    {
        InitializeComponent();
    }

    internal PopoverWindow(ITransparencyStatusProvider transparencyProvider, Action onEscapePressed)
        : this()
    {
        _transparencyProvider = transparencyProvider ?? throw new ArgumentNullException(nameof(transparencyProvider));
        _onEscapePressed = onEscapePressed ?? throw new ArgumentNullException(nameof(onEscapePressed));
    }

    public void AttachViewModel(AvaloniaPopoverViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);

        DetachViewModel();
        _attachedViewModel = viewModel;
        DataContext = viewModel;
        viewModel.PlotDataUpdated += RefreshPlot;
        UpdateSurfaceTransparency();
        RefreshPlot();
    }

    public void RefreshPlot()
    {
        if (_attachedViewModel is { IsFiveDaysVisible: true } vm)
        {
            FiveDayPlotBinder.Bind(FiveDayPlot, vm.FiveDaySlotItems, vm.Theme);
        }
    }

    public void ClearPlotAndClose()
    {
        FiveDayPlotBinder.Clear(FiveDayPlot);
        DetachViewModel();
        Content = null;
        _transparencyProvider = null;
        _onEscapePressed = null;
        Close();
    }

    internal void UpdateSurfaceTransparency()
    {
        if (_attachedViewModel is not AvaloniaPopoverViewModel vm)
        {
            return;
        }

        bool isTransparencyAllowed = _transparencyProvider?.IsTransparencyEnabled() ?? true;
        bool useTransparent = isTransparencyAllowed
            && ActualTransparencyLevel == WindowTransparencyLevel.Transparent;
        vm.ApplyTransparency(useTransparent);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        UpdateSurfaceTransparency();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ActualTransparencyLevelProperty)
        {
            UpdateSurfaceTransparency();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _onEscapePressed?.Invoke();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        DetachViewModel();
        _transparencyProvider = null;
        _onEscapePressed = null;
        base.OnClosed(e);
    }

    private void DetachViewModel()
    {
        if (_attachedViewModel is not null)
        {
            _attachedViewModel.PlotDataUpdated -= RefreshPlot;
            _attachedViewModel.ClearCollections();
            _attachedViewModel = null;
        }

        DataContext = null;
    }
}
