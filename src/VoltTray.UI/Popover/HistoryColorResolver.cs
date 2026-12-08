using SkiaSharp;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UI.Popover;

internal static class HistoryColorResolver
{
    public static SKColor ResolveKwhColor(double kwh, ThemePalette palette) => kwh switch
    {
        _ when kwh >= PopoverLayoutConstants.HistoryKwhDangerThreshold => SKColor.Parse(palette.Danger),
        _ when kwh >= PopoverLayoutConstants.HistoryKwhWarningThreshold => SKColor.Parse(palette.Warning),
        _ => SKColor.Parse(palette.Ok)
    };
}
