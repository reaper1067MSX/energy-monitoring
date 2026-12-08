using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using VoltTray.UI.Hosting;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UiTests;

public sealed class ThemeEngineTests
{
    [AvaloniaFact]
    public void ThemeDictionaries_SwitchDynamicallyFromDarkToLight_AndMatchDesignTokens()
    {
        Application app = Application.Current!;
        var coordinator = new VoltTrayResourceCoordinator();
        coordinator.EnsureLoaded(app, UITheme.Dark);

        Border surfaceSwatch = CreateSwatch(ThemeResourceTokens.SurfaceBrush, 36, 36);
        Border insetSwatch = CreateSwatch(ThemeResourceTokens.SurfaceInsetBrush, 36, 36);
        Border accentSwatch = CreateSwatch(ThemeResourceTokens.AccentBrush, 36, 36);
        Border okChipSwatch = CreateSwatch(ThemeResourceTokens.OkChipBgBrush, 36, 36);
        Border tooltipSwatch = CreateSwatch(ThemeResourceTokens.TooltipBgBrush, 36, 36);

        var statusCheckTemplateIcon = new TemplatedControl
        {
            Width = 24,
            Height = 24,
            [!TemplatedControl.ForegroundProperty] = new DynamicResourceExtension(ThemeResourceTokens.OkChipTextBrush),
            [!TemplatedControl.TemplateProperty] = new DynamicResourceExtension(IconResourceTokens.StatusCheckTemplate)
        };

        var warningImage = new Image
        {
            Width = 24,
            Height = 24,
            [!Image.SourceProperty] = new DynamicResourceExtension(IconResourceTokens.DialogWarning)
        };

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children =
            {
                surfaceSwatch,
                insetSwatch,
                accentSwatch,
                okChipSwatch,
                tooltipSwatch,
                statusCheckTemplateIcon,
                warningImage
            }
        };

        var window = new Window
        {
            Width = 280,
            Height = 64,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Background = Brushes.Transparent,
            Content = panel
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Color darkSurface;
        Color darkInset;
        Color darkAccent;
        Color darkOkChipBg;
        Color darkTooltip;
        List<Color> darkCheckPixels;
        List<Color> darkWarningPixels;

        using (WriteableBitmap? darkFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(darkFrame);
            darkSurface = SampleCenter(darkFrame, surfaceSwatch, window);
            darkInset = SampleCenter(darkFrame, insetSwatch, window);
            darkAccent = SampleCenter(darkFrame, accentSwatch, window);
            darkOkChipBg = SampleCenter(darkFrame, okChipSwatch, window);
            darkTooltip = SampleCenter(darkFrame, tooltipSwatch, window);
            darkCheckPixels = SampleControlPixels(darkFrame, statusCheckTemplateIcon, window);
            darkWarningPixels = SampleControlPixels(darkFrame, warningImage, window);
        }

        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.Surface), darkSurface);
        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.SurfaceInset), darkInset);
        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.Accent), darkAccent);
        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.OkChipBg), darkOkChipBg);
        Assert.Equal(Color.Parse(PopoverLayoutConstants.PopoverTooltipBgHex), darkTooltip);
        Assert.Contains(darkCheckPixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(DarkThemeTokens.Palette.OkChipText)));
        Assert.Contains(darkWarningPixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(DarkThemeTokens.Palette.Warning)));
        Assert.Contains(darkWarningPixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(DarkThemeTokens.Palette.OnWarning)));

        coordinator.ApplyTheme(app, UITheme.Light);
        Dispatcher.UIThread.RunJobs();

        Color lightSurface;
        Color lightInset;
        Color lightAccent;
        Color lightOkChipBg;
        List<Color> lightCheckPixels;
        List<Color> lightWarningPixels;

        using (WriteableBitmap? lightFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(lightFrame);
            lightSurface = SampleCenter(lightFrame, surfaceSwatch, window);
            lightInset = SampleCenter(lightFrame, insetSwatch, window);
            lightAccent = SampleCenter(lightFrame, accentSwatch, window);
            lightOkChipBg = SampleCenter(lightFrame, okChipSwatch, window);
            lightCheckPixels = SampleControlPixels(lightFrame, statusCheckTemplateIcon, window);
            lightWarningPixels = SampleControlPixels(lightFrame, warningImage, window);
        }

        Assert.Equal(Color.Parse(LightThemeTokens.Palette.Surface), lightSurface);
        Assert.Equal(Color.Parse(LightThemeTokens.Palette.SurfaceInset), lightInset);
        Assert.Equal(Color.Parse(LightThemeTokens.Palette.Accent), lightAccent);
        Assert.Equal(Color.Parse(LightThemeTokens.Palette.OkChipBg), lightOkChipBg);
        Assert.NotEqual(darkSurface, lightSurface);
        Assert.NotEqual(darkAccent, lightAccent);
        Assert.Contains(lightCheckPixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(LightThemeTokens.Palette.OkChipText)));
        Assert.Contains(lightWarningPixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(LightThemeTokens.Palette.Warning)));
        Assert.Contains(lightWarningPixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(LightThemeTokens.Palette.OnWarning)));

        coordinator.ApplyTheme(app, UITheme.Dark);
        Dispatcher.UIThread.RunJobs();
        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void ThemeDictionaries_MatchThemeBrushCacheAndDesignTokensForAllKeys()
    {
        Application app = Application.Current!;
        var coordinator = new VoltTrayResourceCoordinator();
        coordinator.EnsureLoaded(app, UITheme.Dark);

        foreach (string key in ThemeResourceTokens.AllBrushKeys)
        {
            Assert.True(app.TryFindResource(key, ThemeVariant.Dark, out object? darkObj), $"Missing Dark resource '{key}'.");
            var darkBrush = Assert.IsAssignableFrom<ISolidColorBrush>(darkObj);
            var expectedDark = Assert.IsAssignableFrom<ISolidColorBrush>(ThemeBrushCache.Dark.GetBrush(key));
            Assert.Equal(expectedDark.Color, darkBrush.Color);

            Assert.True(app.TryFindResource(key, ThemeVariant.Light, out object? lightObj), $"Missing Light resource '{key}'.");
            var lightBrush = Assert.IsAssignableFrom<ISolidColorBrush>(lightObj);
            var expectedLight = Assert.IsAssignableFrom<ISolidColorBrush>(ThemeBrushCache.Light.GetBrush(key));
            Assert.Equal(expectedLight.Color, lightBrush.Color);
        }
    }

    [AvaloniaFact]
    public void VoltTrayAvaloniaApp_RemainsMinimalAtStandby_AndEnsureLoadedIsIdempotent()
    {
        var standbyApp = new VoltTrayAvaloniaApp();
        standbyApp.Initialize();

        Assert.Empty(standbyApp.Resources.MergedDictionaries);
        Assert.Single(standbyApp.Styles);
        Assert.False(standbyApp.Resources.ContainsKey(ThemeResourceTokens.LoadedMarker));

        var coordinator = new VoltTrayResourceCoordinator();
        coordinator.EnsureLoaded(standbyApp, UITheme.Dark);
        int mergedCountAfterFirst = standbyApp.Resources.MergedDictionaries.Count;
        int stylesCountAfterFirst = standbyApp.Styles.Count;

        coordinator.EnsureLoaded(standbyApp, UITheme.Light);
        Assert.Equal(mergedCountAfterFirst, standbyApp.Resources.MergedDictionaries.Count);
        Assert.Equal(stylesCountAfterFirst, standbyApp.Styles.Count);
        Assert.Contains(standbyApp.Styles, style => style is VoltTrayStyles);
        Assert.Equal(ThemeVariant.Light, standbyApp.RequestedThemeVariant);
    }

    [AvaloniaFact]
    public void StitchVtBrushTokens_ResolveExactDarkAndLightPaletteValues()
    {
        Assert.Equal(Color.Parse("#1B1D24"), ((ISolidColorBrush)ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.VtSurfaceBrush)).Color);
        Assert.Equal(Color.Parse("#F4F4F5"), ((ISolidColorBrush)ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.VtOnSurfaceBrush)).Color);
        Assert.Equal(Color.Parse("#5BB8E8"), ((ISolidColorBrush)ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.VtAccentBrush)).Color);
        Assert.Equal(Color.Parse("#323644"), ((ISolidColorBrush)ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.VtBorderBrush)).Color);
        Assert.Equal(Color.Parse("#B8424F"), ((ISolidColorBrush)ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.VtDangerSolidBrush)).Color);

        Assert.Equal(Color.Parse("#F8FAFC"), ((ISolidColorBrush)ThemeBrushCache.Light.GetBrush(ThemeResourceTokens.VtSurfaceBrush)).Color);
        Assert.Equal(Color.Parse("#18181B"), ((ISolidColorBrush)ThemeBrushCache.Light.GetBrush(ThemeResourceTokens.VtOnSurfaceBrush)).Color);
        Assert.Equal(Color.Parse("#0F5E8C"), ((ISolidColorBrush)ThemeBrushCache.Light.GetBrush(ThemeResourceTokens.VtAccentBrush)).Color);
        Assert.Equal(Color.Parse("#DCE2EC"), ((ISolidColorBrush)ThemeBrushCache.Light.GetBrush(ThemeResourceTokens.VtBorderBrush)).Color);
        Assert.Equal(Color.Parse("#A83242"), ((ISolidColorBrush)ThemeBrushCache.Light.GetBrush(ThemeResourceTokens.VtDangerSolidBrush)).Color);
    }

    private static Border CreateSwatch(string brushKey, double width, double height) => new()
    {
        Width = width,
        Height = height,
        [!Border.BackgroundProperty] = new DynamicResourceExtension(brushKey)
    };

    private static Color SampleCenter(WriteableBitmap frame, Control control, Window window)
    {
        Point? origin = control.TranslatePoint(default, window);
        Assert.NotNull(origin);
        int x = (int)Math.Floor(origin.Value.X + (control.Bounds.Width / 2.0));
        int y = (int)Math.Floor(origin.Value.Y + (control.Bounds.Height / 2.0));
        return FramebufferPixelReader.ReadPixelColor(frame, x, y);
    }

    private static List<Color> SampleControlPixels(WriteableBitmap frame, Control control, Window window)
    {
        Point? origin = control.TranslatePoint(default, window);
        Assert.NotNull(origin);
        var rect = new PixelRect(
            (int)Math.Floor(origin.Value.X),
            (int)Math.Floor(origin.Value.Y),
            (int)Math.Ceiling(control.Bounds.Width),
            (int)Math.Ceiling(control.Bounds.Height));
        return FramebufferPixelReader.ReadRegionPixels(frame, rect);
    }
}
