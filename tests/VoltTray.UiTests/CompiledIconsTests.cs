using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using VoltTray.UI.Atoms;
using VoltTray.UI.Models;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UiTests;

public sealed class CompiledIconsTests
{
    public static IEnumerable<object[]> AllIconKeysData() =>
        IconResourceTokens.AllIconKeys.Select(key => new object[] { key });

    public static IEnumerable<object[]> TintableTemplateKeysData() =>
        IconResourceTokens.TintableTemplateKeys.Select(key => new object[] { key });

    [AvaloniaTheory]
    [MemberData(nameof(AllIconKeysData))]
    public void All26CompiledDrawingImages_ResolveAndRenderNonEmptyFrames(string iconKey)
    {
        Application app = Application.Current!;
        var coordinator = new VoltTrayResourceCoordinator();
        coordinator.EnsureLoaded(app, UITheme.Dark);

        Assert.True(app.TryFindResource(iconKey, ThemeVariant.Dark, out object? resource));
        var drawingImage = Assert.IsType<DrawingImage>(resource);

        var image = new Image
        {
            Width = 24,
            Height = 24,
            Stretch = Stretch.Uniform,
            Source = drawingImage
        };

        var window = new Window
        {
            Width = 24,
            Height = 24,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Background = Brushes.Transparent,
            Content = image
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(frame, new PixelRect(0, 0, 24, 24));
        Assert.Contains(pixels, px => px.A > 0);
        Assert.Contains(pixels, px => px.A == 0);

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [MemberData(nameof(TintableTemplateKeysData))]
    public void All21TintableIconTemplates_RenderWithCustomSemanticForeground(string templateKey)
    {
        Application app = Application.Current!;
        var coordinator = new VoltTrayResourceCoordinator();
        coordinator.EnsureLoaded(app, UITheme.Dark);

        Assert.True(app.TryFindResource(templateKey, ThemeVariant.Dark, out object? resource));
        var template = Assert.IsAssignableFrom<IControlTemplate>(resource);

        Color expectedAccent = Color.Parse(DarkThemeTokens.Palette.Accent);
        var control = new TemplatedControl
        {
            Width = 24,
            Height = 24,
            Foreground = ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.AccentBrush),
            Template = template
        };

        var window = new Window
        {
            Width = 24,
            Height = 24,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Background = Brushes.Transparent,
            Content = control
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(frame, new PixelRect(0, 0, 24, 24));
        Assert.Contains(pixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, expectedAccent));

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void SpecialIcons_MenuSettingsDash_TrayOnBatteryDigits_AndDialogWarningTwoTone_RenderAccurately()
    {
        Application app = Application.Current!;
        var coordinator = new VoltTrayResourceCoordinator();
        coordinator.EnsureLoaded(app, UITheme.Dark);

        AssertDashRingOnMenuSettings(app);
        AssertTwoToneDigitsOnTrayOnBattery(app);
        AssertTwoToneWarningIcon(app, coordinator, UITheme.Dark);
        AssertTwoToneWarningIcon(app, coordinator, UITheme.Light);
    }

    private static void AssertDashRingOnMenuSettings(Application app)
    {
        Assert.True(app.TryFindResource(IconResourceTokens.MenuSettings, ThemeVariant.Dark, out object? resource));
        var image = new Image
        {
            Width = 48,
            Height = 48,
            Stretch = Stretch.Uniform,
            Source = Assert.IsType<DrawingImage>(resource)
        };

        var window = new Window
        {
            Width = 48,
            Height = 48,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Background = Brushes.Transparent,
            Content = image
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        var ringAlphas = new List<byte>();
        for (int deg = 0; deg < 360; deg += 5)
        {
            double rad = deg * Math.PI / 180.0;
            int x = (int)Math.Round(24.0 + (16.0 * Math.Cos(rad)));
            int y = (int)Math.Round(24.0 + (16.0 * Math.Sin(rad)));
            ringAlphas.Add(FramebufferPixelReader.ReadPixelColor(frame, x, y).A);
        }

        Assert.Contains(ringAlphas, a => a >= 180);
        Assert.Contains(ringAlphas, a => a <= 120);

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertTwoToneDigitsOnTrayOnBattery(Application app)
    {
        Assert.True(app.TryFindResource(IconResourceTokens.TrayOnBattery, ThemeVariant.Dark, out object? resource));
        var image = new Image
        {
            Width = 24,
            Height = 24,
            Source = Assert.IsType<DrawingImage>(resource)
        };

        var window = new Window
        {
            Width = 24,
            Height = 24,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Background = Brushes.Transparent,
            Content = image
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(frame, new PixelRect(0, 0, 24, 24));
        Color expectedBg = ((ISolidColorBrush)ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.TrayOnBatteryBrush)).Color;
        Color expectedDigits = ((ISolidColorBrush)ThemeBrushCache.Dark.GetBrush(ThemeResourceTokens.OnWarningBrush)).Color;

        Assert.Contains(pixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, expectedBg));
        Assert.Contains(pixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, expectedDigits));

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertTwoToneWarningIcon(
        Application app,
        VoltTrayResourceCoordinator coordinator,
        UITheme theme)
    {
        coordinator.ApplyTheme(app, theme);
        ThemeVariant variant = theme == UITheme.Light ? ThemeVariant.Light : ThemeVariant.Dark;
        Assert.True(app.TryFindResource(IconResourceTokens.DialogWarning, variant, out object? resource));

        var image = new Image
        {
            Width = 24,
            Height = 24,
            Source = Assert.IsType<DrawingImage>(resource)
        };

        var window = new Window
        {
            Width = 24,
            Height = 24,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Background = Brushes.Transparent,
            Content = image
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(frame, new PixelRect(0, 0, 24, 24));
        ThemePalette palette = DesignTokens.GetPalette(theme);

        Assert.Contains(pixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(palette.Warning)));
        Assert.Contains(pixels, px => FramebufferPixelReader.ColorApproximatelyMatches(px, Color.Parse(palette.OnWarning)));

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }
}
