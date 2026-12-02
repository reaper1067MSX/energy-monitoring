using System.Windows;
using System.Windows.Media;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Wpf.Services;

internal sealed class WpfThemeService
{
    public PocThemeMode CurrentMode { get; private set; } = PocThemeMode.Dark;

    public event Action<PocThemeMode>? ThemeChanged;

    public void ApplyTheme(PocThemeMode mode)
    {
        CurrentMode = mode;
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

#pragma warning disable WPF0001
        app.ThemeMode = mode == PocThemeMode.Light ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001

        PocThemePalette palette = PocThemePalette.ForMode(mode);
        ResourceDictionary resources = app.Resources;

        resources["SurfaceBrush"] = CreateFrozenBrush(palette.Surface);
        resources["SurfaceInsetBrush"] = CreateFrozenBrush(palette.SurfaceInset);
        resources["BorderBrushToken"] = CreateFrozenBrush(palette.Border);
        resources["BorderStrongBrush"] = CreateFrozenBrush(palette.BorderStrong);
        resources["DividerBrush"] = CreateFrozenBrush(palette.Border, PocLayoutTokens.DividerAlpha);
        resources["TabTrackBrush"] = CreateFrozenBrush(palette.Border, PocLayoutTokens.HistoryTabContainerAlpha);
        resources["TextBrush"] = CreateFrozenBrush(palette.Text);
        resources["TextMutedBrush"] = CreateFrozenBrush(palette.TextMuted);
        resources["AccentBrush"] = CreateFrozenBrush(palette.Accent);
        resources["OnAccentBrush"] = CreateFrozenBrush(palette.OnAccent);
        resources["ButtonSecondaryBrush"] = CreateFrozenBrush(palette.ButtonSecondary);
        resources["HoverBrush"] = CreateFrozenBrush(palette.Hover);
        resources["DangerBrush"] = CreateFrozenBrush(palette.Danger);
        resources["WarningBrush"] = CreateFrozenBrush(palette.Warning);
        resources["OkBrush"] = CreateFrozenBrush(palette.Ok);
        resources["OkChipBgBrush"] = CreateFrozenBrush(palette.OkChipBg);
        resources["OkChipTextBrush"] = CreateFrozenBrush(palette.OkChipText);
        resources["TooltipBgBrush"] = CreateFrozenBrush(palette.TooltipBg);
        resources["TooltipTextBrush"] = CreateFrozenBrush(palette.TooltipText);

        ThemeChanged?.Invoke(mode);
    }

    public static SolidColorBrush CreateFrozenBrush(string hex, byte alpha = 255)
    {
        var parsed = (Color)ColorConverter.ConvertFromString(hex);
        var color = Color.FromArgb(alpha, parsed.R, parsed.G, parsed.B);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
