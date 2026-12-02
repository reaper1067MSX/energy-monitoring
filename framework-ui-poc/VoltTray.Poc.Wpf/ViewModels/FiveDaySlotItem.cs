using System.Windows;
using System.Windows.Media;

namespace VoltTray.Poc.Wpf.ViewModels;

internal sealed class FiveDaySlotItem
{
    public required string DayLabel { get; init; }
    public required string ValueLabel { get; init; }
    public required bool IsPcOff { get; init; }
    public required Visibility PcOffVisibility { get; init; }
    public required Brush ValueBrush { get; init; }
    public required Brush PcOffFillBrush { get; init; }
    public required Brush PcOffStrokeBrush { get; init; }
    public required string TooltipText { get; init; }
}
