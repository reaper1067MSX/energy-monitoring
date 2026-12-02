using Avalonia.Media;

namespace VoltTray.Poc.Avalonia.ViewModels;

public sealed record MonthDayCellItem(
    string DayText,
    string TooltipText,
    bool IsPcOff,
    bool HasOutage,
    IBrush CellBackgroundBrush,
    IBrush CellBorderBrush,
    IBrush DayForegroundBrush,
    IBrush OutageDotBrush);
