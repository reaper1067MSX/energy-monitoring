using System.Collections.Concurrent;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using VoltTray.Core.History;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Atoms;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UI.Themes;

internal sealed class ThemeBrushCache
{
    private static readonly Lazy<ThemeBrushCache> DarkInstance = new(() => new ThemeBrushCache(UITheme.Dark));
    private static readonly Lazy<ThemeBrushCache> LightInstance = new(() => new ThemeBrushCache(UITheme.Light));

    private readonly ConcurrentDictionary<string, IBrush> _brushes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Key, byte Alpha), IBrush> _alphaBrushes = new();

    private ThemeBrushCache(UITheme theme)
    {
        Theme = theme;
        PopulatePalette(theme);
    }

    public static ThemeBrushCache Dark => DarkInstance.Value;

    public static ThemeBrushCache Light => LightInstance.Value;

    public UITheme Theme { get; }

    public static ThemeBrushCache ForTheme(UITheme theme) => theme == UITheme.Light ? Light : Dark;

    public IBrush GetBrush(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (_brushes.TryGetValue(key, out IBrush? brush))
        {
            return brush;
        }

        throw new KeyNotFoundException($"Theme brush key '{key}' is not registered in ThemeBrushCache.");
    }

    public IBrush GetAlphaBrush(string key, byte alpha)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return _alphaBrushes.GetOrAdd((key, alpha), tuple =>
        {
            IBrush baseBrush = GetBrush(tuple.Key);
            Color baseColor = baseBrush is ISolidColorBrush solid ? solid.Color : Colors.Transparent;
            return new ImmutableSolidColorBrush(Color.FromArgb(tuple.Alpha, baseColor.R, baseColor.G, baseColor.B));
        });
    }

    public IBrush ResolveSeverityBrush(MetricSeverity severity) => severity switch
    {
        MetricSeverity.Critical => GetBrush(ThemeResourceTokens.DangerBrush),
        MetricSeverity.Medium => GetBrush(ThemeResourceTokens.WarningBrush),
        _ => GetBrush(ThemeResourceTokens.OkBrush)
    };

    public IBrush ResolveGridStateBrush(UpsOperationalState state) => state switch
    {
        UpsOperationalState.LineNormal => GetBrush(ThemeResourceTokens.OkBrush),
        UpsOperationalState.OnBattery or UpsOperationalState.Paused => GetBrush(ThemeResourceTokens.WarningBrush),
        UpsOperationalState.BatteryLow or UpsOperationalState.Fault => GetBrush(ThemeResourceTokens.DangerBrush),
        UpsOperationalState.ChargingAvr => GetBrush(ThemeResourceTokens.AccentBrush),
        _ => GetBrush(ThemeResourceTokens.TextMutedBrush)
    };

    public (IBrush Background, IBrush Foreground) ResolveStatusChipBrushes(UpsOperationalState state) => state switch
    {
        UpsOperationalState.LineNormal => (
            GetBrush(ThemeResourceTokens.OkChipBgBrush),
            GetBrush(ThemeResourceTokens.OkChipTextBrush)),
        UpsOperationalState.OnBattery or UpsOperationalState.Paused => (
            GetBrush(ThemeResourceTokens.AmberChipBgBrush),
            GetBrush(ThemeResourceTokens.WarningBrush)),
        UpsOperationalState.BatteryLow or UpsOperationalState.Fault => (
            GetBrush(ThemeResourceTokens.RedChipBgBrush),
            GetBrush(ThemeResourceTokens.DangerBrush)),
        UpsOperationalState.ChargingAvr => (
            GetBrush(ThemeResourceTokens.CyanChipBgBrush),
            GetBrush(ThemeResourceTokens.CyanTextBrush)),
        _ => (
            GetBrush(ThemeResourceTokens.NeutralChipBgBrush),
            GetBrush(ThemeResourceTokens.TextMutedBrush))
    };

    public (IBrush Fill, IBrush Border, IBrush Text) ResolveCalendarCellBrushes(MetricSeverity severity, bool isOff)
    {
        if (isOff)
        {
            return (
                GetAlphaBrush(ThemeResourceTokens.TextMutedBrush, PopoverLayoutConstants.HistoryCalendarOffFillAlpha),
                GetAlphaBrush(ThemeResourceTokens.TextMutedBrush, PopoverLayoutConstants.HistoryCalendarOffStrokeAlpha),
                GetBrush(ThemeResourceTokens.TextMutedBrush));
        }

        string toneKey = severity switch
        {
            MetricSeverity.Critical => ThemeResourceTokens.DangerBrush,
            MetricSeverity.Medium => ThemeResourceTokens.WarningBrush,
            _ => ThemeResourceTokens.OkBrush
        };

        return (
            GetAlphaBrush(toneKey, PopoverLayoutConstants.HistoryCalendarActiveFillAlpha),
            GetAlphaBrush(toneKey, PopoverLayoutConstants.HistoryCalendarActiveStrokeAlpha),
            GetBrush(toneKey));
    }

    private void PopulatePalette(UITheme theme)
    {
        bool isLight = theme == UITheme.Light;
        ThemePalette palette = DesignTokens.GetPalette(theme);
        IReadOnlyDictionary<UpsOperationalState, string> trayMap = isLight
            ? LightThemeTokens.TrayStateColors
            : DarkThemeTokens.TrayStateColors;
        string defaultTrayColor = isLight
            ? LightThemeTokens.DefaultTrayColor
            : DarkThemeTokens.DefaultTrayColor;

        Register(ThemeResourceTokens.SurfaceBrush, ParseBrush(palette.Surface));
        Register(
            ThemeResourceTokens.AcrylicSurfaceBrush,
            ParseBrush(palette.Surface, isLight ? PopoverLayoutConstants.AcrylicLightSurfaceAlpha : PopoverLayoutConstants.AcrylicDarkSurfaceAlpha));
        Register(ThemeResourceTokens.SurfaceInsetBrush, ParseBrush(palette.SurfaceInset));
        Register(
            ThemeResourceTokens.AcrylicSurfaceInsetBrush,
            ParseBrush(palette.SurfaceInset, isLight ? PopoverLayoutConstants.AcrylicLightInsetAlpha : PopoverLayoutConstants.AcrylicDarkInsetAlpha));
        Register(ThemeResourceTokens.BorderBrush, ParseBrush(palette.Border));
        Register(ThemeResourceTokens.BorderStrongBrush, ParseBrush(palette.BorderStrong));
        Register(
            ThemeResourceTokens.FrameBorderBrush,
            isLight
                ? ParseBrush(palette.Border)
                : ParseBrush(SvgIconConstants.DefaultWhiteHex, ThemeResourceTokens.DarkFrameBorderAlpha));
        Register(ThemeResourceTokens.DividerBrush, ParseBrush(palette.Border, PopoverLayoutConstants.DividerAlpha));
        Register(ThemeResourceTokens.TextBrush, ParseBrush(palette.Text));
        Register(ThemeResourceTokens.TextMutedBrush, ParseBrush(palette.TextMuted));
        Register(ThemeResourceTokens.AccentBrush, ParseBrush(palette.Accent));
        Register(ThemeResourceTokens.OnAccentBrush, ParseBrush(palette.OnAccent));
        Register(ThemeResourceTokens.ButtonSecondaryBrush, ParseBrush(palette.ButtonSecondary));
        Register(ThemeResourceTokens.HoverBrush, ParseBrush(palette.Hover));
        Register(ThemeResourceTokens.DangerBrush, ParseBrush(palette.Danger));
        Register(ThemeResourceTokens.WarningBrush, ParseBrush(palette.Warning));
        Register(ThemeResourceTokens.OnWarningBrush, ParseBrush(palette.OnWarning));
        Register(ThemeResourceTokens.OkBrush, ParseBrush(palette.Ok));
        Register(ThemeResourceTokens.OkChipBgBrush, ParseBrush(palette.OkChipBg));
        Register(ThemeResourceTokens.OkChipTextBrush, ParseBrush(palette.OkChipText));
        Register(ThemeResourceTokens.ToggleKnobOnBrush, ParseBrush(palette.ToggleKnobOn));
        Register(ThemeResourceTokens.TaskbarBrush, ParseBrush(palette.Taskbar));
        Register(ThemeResourceTokens.IconBrush, ParseBrush(palette.Icon));

        Register(
            ThemeResourceTokens.AmberChipBgBrush,
            ParseBrush(isLight ? PopoverLayoutConstants.LightAmberChipBg : PopoverLayoutConstants.DarkAmberChipBg));
        Register(
            ThemeResourceTokens.RedChipBgBrush,
            ParseBrush(isLight ? PopoverLayoutConstants.LightRedChipBg : PopoverLayoutConstants.DarkRedChipBg));
        Register(
            ThemeResourceTokens.CyanChipBgBrush,
            ParseBrush(isLight ? PopoverLayoutConstants.LightCyanChipBg : PopoverLayoutConstants.DarkCyanChipBg));
        Register(
            ThemeResourceTokens.CyanTextBrush,
            ParseBrush(isLight ? PopoverLayoutConstants.LightCyanText : PopoverLayoutConstants.DarkCyanText));
        Register(
            ThemeResourceTokens.NeutralChipBgBrush,
            ParseBrush(isLight ? PopoverLayoutConstants.LightNeutralChipBg : PopoverLayoutConstants.DarkNeutralChipBg));

        Register(ThemeResourceTokens.TooltipBgBrush, ParseBrush(PopoverLayoutConstants.PopoverTooltipBgHex));
        Register(ThemeResourceTokens.TooltipTextBrush, ParseBrush(PopoverLayoutConstants.PopoverTooltipTextHex));
        Register(
            ThemeResourceTokens.TooltipBorderBrush,
            ParseBrush(SvgIconConstants.DefaultWhiteHex, PopoverLayoutConstants.PopoverTooltipBorderAlpha));
        Register(ThemeResourceTokens.TabTrackBrush, ParseBrush(palette.Border, PopoverLayoutConstants.HistoryTabContainerAlpha));
        Register(ThemeResourceTokens.TabActiveBgBrush, ParseBrush(palette.Text, PopoverLayoutConstants.HistoryTabActiveFillAlpha));
        Register(ThemeResourceTokens.PcOffFillBrush, ParseBrush(palette.TextMuted, PopoverLayoutConstants.HistoryPcOffFillAlpha));
        Register(ThemeResourceTokens.PcOffStrokeBrush, ParseBrush(palette.TextMuted, PopoverLayoutConstants.HistoryPcOffStrokeAlpha));
        Register(ThemeResourceTokens.SelfTestBorderBrush, ParseBrush(palette.Accent, PopoverLayoutConstants.SelfTestAccentBorderAlpha));
        Register(ThemeResourceTokens.CalendarOffFillBrush, ParseBrush(palette.TextMuted, PopoverLayoutConstants.HistoryCalendarOffFillAlpha));
        Register(ThemeResourceTokens.CalendarOffStrokeBrush, ParseBrush(palette.TextMuted, PopoverLayoutConstants.HistoryCalendarOffStrokeAlpha));
        Register(ThemeResourceTokens.BannerWarningBgBrush, ParseBrush(palette.Warning, PopoverLayoutConstants.BannerBgAlpha));
        Register(ThemeResourceTokens.BannerWarningBorderBrush, ParseBrush(palette.Warning, PopoverLayoutConstants.BannerBorderAlpha));
        Register(ThemeResourceTokens.BannerDangerBgBrush, ParseBrush(palette.Danger, PopoverLayoutConstants.BannerBgAlpha));
        Register(ThemeResourceTokens.BannerDangerBorderBrush, ParseBrush(palette.Danger, PopoverLayoutConstants.BannerBorderAlpha));
        Register(ThemeResourceTokens.BannerNeutralBgBrush, ParseBrush(palette.TextMuted, PopoverLayoutConstants.BannerBgAlpha));
        Register(ThemeResourceTokens.BannerNeutralBorderBrush, ParseBrush(palette.TextMuted, PopoverLayoutConstants.BannerBorderAlpha));
        Register(ThemeResourceTokens.BannerAccentBgBrush, ParseBrush(palette.Accent, PopoverLayoutConstants.BannerBgAlpha));
        Register(ThemeResourceTokens.BannerAccentBorderBrush, ParseBrush(palette.Accent, PopoverLayoutConstants.BannerBorderAlpha));

        Register(ThemeResourceTokens.TrayOnlineBrush, ParseBrush(trayMap[UpsOperationalState.LineNormal]));
        Register(ThemeResourceTokens.TrayOnBatteryBrush, ParseBrush(trayMap[UpsOperationalState.OnBattery]));
        Register(ThemeResourceTokens.TrayAvrBrush, ParseBrush(trayMap[UpsOperationalState.ChargingAvr]));
        Register(ThemeResourceTokens.TrayFaultBrush, ParseBrush(trayMap[UpsOperationalState.Fault]));
        Register(
            ThemeResourceTokens.TrayFaultDetailBrush,
            ParseBrush(isLight ? palette.OnWarning : SvgIconConstants.DefaultFaultDetailHex));
        Register(ThemeResourceTokens.TrayNoCommBrush, ParseBrush(defaultTrayColor));
        Register(ThemeResourceTokens.TrayIconOutlineBrush, ParseBrush(palette.Icon));

        Register(ThemeResourceTokens.VtSurfaceBrush, ParseBrush(palette.Surface));
        Register(ThemeResourceTokens.VtOnSurfaceBrush, ParseBrush(palette.Text));
        Register(ThemeResourceTokens.VtSurfaceInsetBrush, ParseBrush(palette.SurfaceInset));
        Register(ThemeResourceTokens.VtSurfaceSubtleBrush, ParseBrush(string.IsNullOrEmpty(palette.SurfaceSubtle) ? palette.Hover : palette.SurfaceSubtle));
        Register(ThemeResourceTokens.VtBorderBrush, ParseBrush(palette.Border));
        Register(ThemeResourceTokens.VtBorderSubtleBrush, ParseBrush(string.IsNullOrEmpty(palette.BorderSubtle) ? palette.Border : palette.BorderSubtle));
        Register(ThemeResourceTokens.VtTextMutedBrush, ParseBrush(palette.TextMuted));
        Register(ThemeResourceTokens.VtAccentBrush, ParseBrush(palette.Accent));
        Register(ThemeResourceTokens.VtOnAccentBrush, ParseBrush(palette.OnAccent));
        Register(ThemeResourceTokens.VtAccentTintBrush, ParseBrush(string.IsNullOrEmpty(palette.AccentTint) ? palette.Hover : palette.AccentTint));
        Register(ThemeResourceTokens.VtOkBrush, ParseBrush(palette.Ok));
        Register(ThemeResourceTokens.VtOkTintBrush, ParseBrush(palette.OkChipBg));
        Register(ThemeResourceTokens.VtWarningBrush, ParseBrush(palette.Warning));
        Register(ThemeResourceTokens.VtWarningTintBrush, ParseBrush(string.IsNullOrEmpty(palette.WarningTint) ? palette.OkChipBg : palette.WarningTint));
        Register(ThemeResourceTokens.VtDangerBrush, ParseBrush(palette.Danger));
        Register(ThemeResourceTokens.VtDangerSolidBrush, ParseBrush(string.IsNullOrEmpty(palette.DangerSolid) ? palette.Danger : palette.DangerSolid));
        Register(ThemeResourceTokens.VtOnDangerSolidBrush, ParseBrush(palette.OnDangerSolid));
        Register(ThemeResourceTokens.VtDangerTintBrush, ParseBrush(string.IsNullOrEmpty(palette.DangerTint) ? palette.OkChipBg : palette.DangerTint));
    }

    private void Register(string key, IBrush brush) => _brushes[key] = brush;

    private static IBrush ParseBrush(string hex, byte alpha = byte.MaxValue)
    {
        Color color = Color.Parse(hex);
        if (alpha != byte.MaxValue)
        {
            color = Color.FromArgb(alpha, color.R, color.G, color.B);
        }

        return new ImmutableSolidColorBrush(color);
    }
}
