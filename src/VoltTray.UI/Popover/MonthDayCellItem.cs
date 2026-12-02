using Avalonia.Media;

namespace VoltTray.UI.Popover;

internal sealed record MonthDayCellItem(
    string DayText,
    string TooltipText,
    bool IsPcOff,
    bool HasOutage,
    IBrush CellBackgroundBrush,
    IBrush CellBorderBrush,
    IBrush DayForegroundBrush,
    IBrush OutageDotBrush);
