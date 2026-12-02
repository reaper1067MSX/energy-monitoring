using System.Windows;
using System.Windows.Media;

namespace VoltTray.Poc.Wpf.ViewModels;

internal sealed class CalendarCellItem
{
    public required bool IsPlaceholder { get; init; }
    public required string DayText { get; init; }
    public required bool IsPcOff { get; init; }
    public required Visibility ContentVisibility { get; init; }
    public required Visibility ActiveBorderVisibility { get; init; }
    public required Visibility PcOffBorderVisibility { get; init; }
    public required Visibility OutageDotVisibility { get; init; }
    public required Brush CellBackgroundBrush { get; init; }
    public required Brush CellBorderBrush { get; init; }
    public required Brush DayForegroundBrush { get; init; }
    public required Brush OutageDotBrush { get; init; }
    public string? TooltipText { get; init; }
}
