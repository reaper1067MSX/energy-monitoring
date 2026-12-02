using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.Wpf.Interop;
using VoltTray.Poc.Wpf.Rendering;
using VoltTray.Poc.Wpf.ViewModels;

namespace VoltTray.Poc.Wpf.Views;

internal sealed partial class PopoverWindow : Window
{
    private const int ShowGraceMs = 250;

    private DateTimeOffset? _lastShownAt;
    private DateTimeOffset? _lastHiddenAt;

    public PopoverWindow()
    {
        InitializeComponent();
        Deactivated += OnWindowDeactivated;
        PreviewKeyDown += OnWindowPreviewKeyDown;
    }

    public bool SuppressAutoHide { get; set; }

    public void AttachViewModel(PopoverViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        DataContext = viewModel;
        viewModel.PlotDataUpdated += () => RefreshPlot(viewModel);
        RefreshPlot(viewModel);
    }

    public void RefreshPlot(PopoverViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (viewModel.IsFiveDaysVisible)
        {
            FiveDayScottPlotAdapter.Bind(FiveDayPlot, viewModel.FiveDayBars, viewModel.ThemeMode);
        }
    }

    public void PositionNearWorkAreaBottomRight()
    {
        PresentationSource? source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
        Rect workArea = NativeWin32Placement.GetCurrentMonitorWorkAreaDip(scaleX, scaleY);

        double margin = PocLayoutTokens.PopoverEdgeMarginPx;
        Left = Math.Max(workArea.Left + margin, workArea.Right - PocLayoutTokens.PopoverWidth - margin);
        Top = Math.Max(workArea.Top + margin, workArea.Bottom - PocLayoutTokens.PopoverCardHeight - margin);
    }

    public bool IsToggleDebounced()
    {
        if (IsVisible || _lastHiddenAt is not DateTimeOffset lastHidden)
        {
            return false;
        }

        return (DateTimeOffset.UtcNow - lastHidden).TotalMilliseconds < PocLayoutTokens.PopoverDebounceMs;
    }

    public new void Show()
    {
        _lastShownAt = DateTimeOffset.UtcNow;
        base.Show();
    }

    public new void Hide()
    {
        if (IsVisible)
        {
            _lastHiddenAt = DateTimeOffset.UtcNow;
        }

        base.Hide();
    }

    public async Task<int> ProbeMonthTooltipsAsync(int sampleCount)
    {
        MonthCalendarItems.UpdateLayout();
        int probed = 0;

        for (int i = 0; i < MonthCalendarItems.Items.Count && probed < sampleCount; i++)
        {
            if (MonthCalendarItems.ItemContainerGenerator.ContainerFromIndex(i) is not ContentPresenter container)
            {
                continue;
            }

            if (VisualTreeHelper.GetChildrenCount(container) == 0 ||
                VisualTreeHelper.GetChild(container, 0) is not Border border ||
                border.DataContext is not CalendarCellItem cell ||
                cell.IsPlaceholder ||
                string.IsNullOrWhiteSpace(cell.TooltipText))
            {
                continue;
            }

            var tip = new ToolTip
            {
                Content = cell.TooltipText,
                PlacementTarget = border,
                Placement = PlacementMode.Top,
                IsOpen = true
            };
            await Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.Render);
            tip.IsOpen = false;
            await Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.Render);
            probed++;
        }

        return probed;
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (SuppressAutoHide || !IsVisible)
        {
            return;
        }

        if (_lastShownAt is DateTimeOffset shown && (DateTimeOffset.UtcNow - shown).TotalMilliseconds < ShowGraceMs)
        {
            return;
        }

        Hide();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsVisible)
        {
            Hide();
            e.Handled = true;
        }
    }
}
