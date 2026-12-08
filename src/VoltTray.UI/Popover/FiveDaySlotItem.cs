using Avalonia.Media;
using VoltTray.Core.History;

namespace VoltTray.UI.Popover;

internal sealed record FiveDaySlotItem(
    string DayLabel,
    string ValueLabel,
    bool IsPcOff,
    double EnergyKwh,
    MetricSeverity Severity,
    string TooltipText,
    IBrush ValueBrush,
    IBrush PcOffStrokeBrush,
    IBrush PcOffFillBrush,
    double BarHeight,
    IBrush BarFillBrush);
