using Avalonia.Media;

namespace VoltTray.Poc.Avalonia.ViewModels;

public sealed record FiveDaySlotItem(
    string DayLabel,
    string ValueLabel,
    bool IsPcOff,
    string TooltipText,
    IBrush ValueBrush,
    IBrush PcOffStrokeBrush,
    IBrush PcOffFillBrush);
