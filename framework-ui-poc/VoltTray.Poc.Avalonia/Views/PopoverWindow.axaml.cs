using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using VoltTray.Poc.Avalonia.ViewModels;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Avalonia.Views;

public sealed partial class PopoverWindow : Window
{
    public PopoverWindow()
    {
        InitializeComponent();
        Deactivated += OnWindowDeactivated;
    }

    public bool SuppressAutoHide { get; set; }
    public DateTimeOffset? LastHiddenAt { get; private set; }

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
            FiveDayPlotBinder.Bind(FiveDayPlot, viewModel.FiveDayBars, viewModel.ThemeMode);
        }
    }

    public void PositionNearWorkAreaBottomRight()
    {
        PixelRect workArea = Screens.Primary?.WorkingArea
            ?? new PixelRect(0, 0, 1920, 1040);

        double scaling = Screens.Primary?.Scaling ?? 1.0;
        int pixelWidth = (int)Math.Round(PocLayoutTokens.PopoverWidth * scaling);
        int pixelHeight = (int)Math.Round(PocLayoutTokens.PopoverCardHeight * scaling);
        int margin = (int)Math.Round(PocLayoutTokens.PopoverEdgeMarginPx * scaling);

        int x = Math.Max(workArea.X + margin, workArea.Right - pixelWidth - margin);
        int y = Math.Max(workArea.Y + margin, workArea.Bottom - pixelHeight - margin);
        Position = new PixelPoint(x, y);
    }

    public bool IsToggleDebounced()
    {
        if (IsVisible || LastHiddenAt is not DateTimeOffset lastHidden)
        {
            return false;
        }

        return (DateTimeOffset.UtcNow - lastHidden).TotalMilliseconds < PocLayoutTokens.PopoverDebounceMs;
    }

    public new void Hide()
    {
        if (IsVisible)
        {
            LastHiddenAt = DateTimeOffset.UtcNow;
        }

        base.Hide();
    }

    public IReadOnlyList<Control> GetMonthDayTooltipTargets(int maxCount)
    {
        var targets = new List<Control>(maxCount);
        foreach (Visual descendant in MonthCalendarItems.GetVisualDescendants())
        {
            if (descendant is Border border && ToolTip.GetTip(border) is not null)
            {
                targets.Add(border);
                if (targets.Count >= maxCount)
                {
                    break;
                }
            }
        }

        return targets;
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (!SuppressAutoHide && IsVisible)
        {
            Hide();
        }
    }
}
