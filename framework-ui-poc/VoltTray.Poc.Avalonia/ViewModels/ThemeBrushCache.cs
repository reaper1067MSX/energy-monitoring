using System.Collections.Concurrent;
using Avalonia.Media;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Avalonia.ViewModels;

internal sealed class ThemeBrushCache
{
    private static readonly ConcurrentDictionary<string, IBrush> BrushCache = new(StringComparer.Ordinal);

    public PocThemePalette Palette { get; }
    public IBrush TextBrush { get; }
    public IBrush TextMutedBrush { get; }
    public IBrush AccentBrush { get; }
    public IBrush OkBrush { get; }
    public IBrush WarningBrush { get; }
    public IBrush DangerBrush { get; }
    public IBrush TabActiveBgBrush { get; }
    public IBrush TabInactiveBgBrush { get; }
    public IBrush PcOffFillBrush { get; }
    public IBrush PcOffStrokeBrush { get; }
    public IBrush CalendarOffFillBrush { get; }
    public IBrush CalendarOffStrokeBrush { get; }

    private ThemeBrushCache(PocThemeMode mode)
    {
        Palette = PocThemePalette.ForMode(mode);
        TextBrush = GetBrush(Palette.Text);
        TextMutedBrush = GetBrush(Palette.TextMuted);
        AccentBrush = GetBrush(Palette.Accent);
        OkBrush = GetBrush(Palette.Ok);
        WarningBrush = GetBrush(Palette.Warning);
        DangerBrush = GetBrush(Palette.Danger);
        TabActiveBgBrush = GetAlphaBrush(Palette.Text, PocLayoutTokens.HistoryTabActiveFillAlpha);
        TabInactiveBgBrush = Brushes.Transparent;
        PcOffFillBrush = GetAlphaBrush(Palette.TextMuted, 20);
        PcOffStrokeBrush = GetAlphaBrush(Palette.TextMuted, 115);
        CalendarOffFillBrush = GetAlphaBrush(Palette.TextMuted, PocLayoutTokens.HistoryCalendarOffFillAlpha);
        CalendarOffStrokeBrush = GetAlphaBrush(Palette.TextMuted, PocLayoutTokens.HistoryCalendarOffStrokeAlpha);
    }

    public static ThemeBrushCache Dark { get; } = new(PocThemeMode.Dark);
    public static ThemeBrushCache Light { get; } = new(PocThemeMode.Light);

    public static ThemeBrushCache ForMode(PocThemeMode mode) =>
        mode == PocThemeMode.Light ? Light : Dark;

    public static IBrush GetBrush(string hex) =>
        BrushCache.GetOrAdd(hex, static h => new SolidColorBrush(Color.Parse(h)));

    public static IBrush GetAlphaBrush(string hex, byte alpha)
    {
        string key = $"{alpha:X2}:{hex}";
        return BrushCache.GetOrAdd(key, _ =>
        {
            Color c = Color.Parse(hex);
            return new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
        });
    }

    public IBrush ResolveSeverityBrush(MetricSeverity severity) => severity switch
    {
        MetricSeverity.Critical => DangerBrush,
        MetricSeverity.Medium => WarningBrush,
        _ => OkBrush
    };

    public IBrush ResolveGridStateBrush(UpsOperationalState state) => state switch
    {
        UpsOperationalState.LineNormal => OkBrush,
        UpsOperationalState.OnBattery or UpsOperationalState.Paused => WarningBrush,
        UpsOperationalState.BatteryLow or UpsOperationalState.Fault => DangerBrush,
        UpsOperationalState.ChargingAvr => AccentBrush,
        _ => TextMutedBrush
    };

    public (IBrush Background, IBrush Border) ResolveCalendarCellBrushes(MetricSeverity severity)
    {
        string hex = severity switch
        {
            MetricSeverity.Critical => Palette.Danger,
            MetricSeverity.Medium => Palette.Warning,
            _ => Palette.Ok
        };

        return (
            GetAlphaBrush(hex, PocLayoutTokens.HistoryCalendarActiveFillAlpha),
            GetAlphaBrush(hex, PocLayoutTokens.HistoryCalendarActiveStrokeAlpha));
    }
}
