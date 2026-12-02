using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UiTests;

public sealed class AvaloniaHeadlessSmokeTests
{
    [AvaloniaFact]
    public void HeadlessPopoverShell_LifecycleLayoutAndRenderedSurface_ReflectsDesignTokens()
    {
        Assert.True(Dispatcher.UIThread.CheckAccess());

        ThemePalette darkPalette = DesignTokens.GetPalette(UITheme.Dark);
        Color expectedSurface = Color.Parse(darkPalette.Surface);
        var surfacePadding = new Thickness(DesignTokens.Sizes.PopoverEdgeMarginPx);

        var titleBlock = new TextBlock
        {
            Text = LocalizationConstants.CardDefaultTitle,
            FontSize = DesignTokens.Typography.Subtitle,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Foreground = new SolidColorBrush(Color.Parse(darkPalette.Text))
        };

        var rootSurface = new Border
        {
            CornerRadius = new CornerRadius(DesignTokens.Radii.Card),
            Padding = surfacePadding,
            Background = new SolidColorBrush(expectedSurface),
            Child = titleBlock
        };

        var window = new Window
        {
            Width = DesignTokens.Sizes.PopoverWidth,
            Height = DesignTokens.Sizes.PopoverCardHeight,
            Title = LocalizationConstants.CardDefaultTitle,
            Background = new SolidColorBrush(expectedSurface),
            Content = rootSurface
        };

        Assert.False(window.IsVisible);
        Assert.Equal(default, window.Bounds.Size);

        window.Show();
        Dispatcher.UIThread.RunJobs();

        var expectedSize = new Size(DesignTokens.Sizes.PopoverWidth, DesignTokens.Sizes.PopoverCardHeight);
        Assert.True(window.IsVisible);
        Assert.Equal(expectedSize, window.Bounds.Size);
        Assert.Equal(expectedSize, window.ClientSize);
        Assert.Equal(expectedSize, rootSurface.Bounds.Size);
        Assert.True(titleBlock.Bounds.Left >= surfacePadding.Left);
        Assert.True(titleBlock.Bounds.Top >= surfacePadding.Top);
        Assert.True(titleBlock.Bounds.Width > 0 && titleBlock.Bounds.Height > 0);
        Assert.True(titleBlock.Bounds.Right <= rootSurface.Bounds.Width - surfacePadding.Right);

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal(
            new PixelSize(DesignTokens.Sizes.PopoverWidth, DesignTokens.Sizes.PopoverCardHeight),
            frame.PixelSize);

        Color centerPixel = ReadPixelColor(
            frame,
            DesignTokens.Sizes.PopoverWidth / 2,
            DesignTokens.Sizes.PopoverCardHeight / 2);
        Assert.Equal(expectedSurface, centerPixel);

        Point? titleOrigin = titleBlock.TranslatePoint(default, window);
        Assert.NotNull(titleOrigin);
        var titlePixelBounds = new PixelRect(
            (int)Math.Floor(titleOrigin.Value.X),
            (int)Math.Floor(titleOrigin.Value.Y),
            (int)Math.Ceiling(titleBlock.Bounds.Width),
            (int)Math.Ceiling(titleBlock.Bounds.Height));
        Assert.True(HasAnyPixelDifferentFrom(frame, titlePixelBounds, expectedSurface));

        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IsVisible);
    }

    [AvaloniaFact]
    public void HeadlessWindow_ThemeBrushSwitch_ChangesRenderedFramebufferPixels()
    {
        ThemePalette darkPalette = DesignTokens.GetPalette(UITheme.Dark);
        ThemePalette lightPalette = DesignTokens.GetPalette(UITheme.Light);
        Color expectedDarkSurface = Color.Parse(darkPalette.Surface);
        Color expectedLightSurface = Color.Parse(lightPalette.Surface);
        Color expectedDarkPaused = Color.Parse(
            DesignTokens.GetTrayStateColor(UpsOperationalState.Paused, isLightTaskbar: false));
        Color expectedLightPaused = Color.Parse(
            DesignTokens.GetTrayStateColor(UpsOperationalState.Paused, isLightTaskbar: true));

        int indicatorSize = DesignTokens.Sizes.MenuItemHeight;
        var stateIndicator = new Border
        {
            Width = indicatorSize,
            Height = indicatorSize,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(expectedDarkPaused)
        };

        var rootSurface = new Border
        {
            Padding = new Thickness(DesignTokens.Sizes.PopoverEdgeMarginPx),
            Background = new SolidColorBrush(expectedDarkSurface),
            Child = stateIndicator
        };

        var window = new Window
        {
            Width = DesignTokens.Sizes.PopoverWidth,
            Height = DesignTokens.Sizes.ExitDialogHeight,
            Background = new SolidColorBrush(expectedDarkSurface),
            Content = rootSurface
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Point? indicatorOrigin = stateIndicator.TranslatePoint(default, window);
        Assert.NotNull(indicatorOrigin);
        int indicatorSampleX = (int)Math.Floor(indicatorOrigin.Value.X) + (indicatorSize / 2);
        int indicatorSampleY = (int)Math.Floor(indicatorOrigin.Value.Y) + (indicatorSize / 2);
        int surfaceSampleX = DesignTokens.Sizes.PopoverWidth / 2;
        int surfaceSampleY = DesignTokens.Sizes.ExitDialogHeight / 2;

        Color darkSurfacePixel;
        Color darkIndicatorPixel;
        using (WriteableBitmap? darkFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(darkFrame);
            darkSurfacePixel = ReadPixelColor(darkFrame, surfaceSampleX, surfaceSampleY);
            darkIndicatorPixel = ReadPixelColor(darkFrame, indicatorSampleX, indicatorSampleY);
        }

        Assert.Equal(expectedDarkSurface, darkSurfacePixel);
        Assert.Equal(expectedDarkPaused, darkIndicatorPixel);

        window.Background = new SolidColorBrush(expectedLightSurface);
        rootSurface.Background = new SolidColorBrush(expectedLightSurface);
        stateIndicator.Background = new SolidColorBrush(expectedLightPaused);
        Dispatcher.UIThread.RunJobs();

        Color lightSurfacePixel;
        Color lightIndicatorPixel;
        using (WriteableBitmap? lightFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(lightFrame);
            lightSurfacePixel = ReadPixelColor(lightFrame, surfaceSampleX, surfaceSampleY);
            lightIndicatorPixel = ReadPixelColor(lightFrame, indicatorSampleX, indicatorSampleY);
        }

        Assert.Equal(expectedLightSurface, lightSurfacePixel);
        Assert.Equal(expectedLightPaused, lightIndicatorPixel);
        Assert.NotEqual(darkSurfacePixel, lightSurfacePixel);
        Assert.NotEqual(darkIndicatorPixel, lightIndicatorPixel);

        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.False(window.IsVisible);
    }

    private static Color ReadPixelColor(WriteableBitmap bitmap, int x, int y)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        int bytesPerPixel = fb.RowBytes / fb.Size.Width;
        int offset = (y * fb.RowBytes) + (x * bytesPerPixel);
        byte b0 = Marshal.ReadByte(fb.Address, offset);
        byte b1 = Marshal.ReadByte(fb.Address, offset + 1);
        byte b2 = Marshal.ReadByte(fb.Address, offset + 2);
        byte b3 = Marshal.ReadByte(fb.Address, offset + 3);

        if (fb.Format == PixelFormat.Bgra8888)
        {
            return Color.FromArgb(b3, b2, b1, b0);
        }

        if (fb.Format == PixelFormat.Rgba8888)
        {
            return Color.FromArgb(b3, b0, b1, b2);
        }

        throw new NotSupportedException($"Unsupported framebuffer format: {fb.Format}");
    }

    private static bool HasAnyPixelDifferentFrom(WriteableBitmap bitmap, PixelRect region, Color background)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        int bytesPerPixel = fb.RowBytes / fb.Size.Width;
        bool isBgra = fb.Format == PixelFormat.Bgra8888;
        if (!isBgra && fb.Format != PixelFormat.Rgba8888)
        {
            throw new NotSupportedException($"Unsupported framebuffer format: {fb.Format}");
        }

        int startX = Math.Max(0, region.X);
        int startY = Math.Max(0, region.Y);
        int endX = Math.Min(fb.Size.Width, region.Right);
        int endY = Math.Min(fb.Size.Height, region.Bottom);

        for (int y = startY; y < endY; y++)
        {
            for (int x = startX; x < endX; x++)
            {
                int offset = (y * fb.RowBytes) + (x * bytesPerPixel);
                byte b0 = Marshal.ReadByte(fb.Address, offset);
                byte b1 = Marshal.ReadByte(fb.Address, offset + 1);
                byte b2 = Marshal.ReadByte(fb.Address, offset + 2);
                byte b3 = Marshal.ReadByte(fb.Address, offset + 3);
                Color pixel = isBgra ? Color.FromArgb(b3, b2, b1, b0) : Color.FromArgb(b3, b0, b1, b2);
                if (pixel != background)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
