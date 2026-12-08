using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Models;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UiTests;

public sealed class ExitDialogWindowTests
{
    [AvaloniaFact]
    public void ExitDialogWindow_RendersThemeSurface_AndEnforces36PxActionButtons()
    {
        var view = new AvaloniaExitDialogView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        ExitDialogWindow window = view.CreateWindow(UITheme.Dark, "Online · 100% (≈ 29 min)");
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(DesignTokens.Sizes.ExitDialogWidth, window.Width);
        Assert.True(window.KeepRunningButton.Bounds.Height >= DesignTokens.Sizes.ButtonHeight);
        Assert.True(window.CloseButton.Bounds.Height >= DesignTokens.Sizes.ButtonHeight);
        Assert.Equal(LocalizationConstants.ExitTitleEn, window.TitleText.Text);
        Assert.Equal(LocalizationConstants.ExitBodyEn, window.BodyText.Text);
        Assert.True(window.UpsStateSummaryCard.IsVisible);
        Assert.Equal("Online · 100% (≈ 29 min)", window.UpsStateSummaryText.Text);

        using (WriteableBitmap? darkFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(darkFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                darkFrame,
                new PixelRect(0, 0, darkFrame.PixelSize.Width, darkFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(DarkThemeTokens.Palette.Surface));
        }

        var lightView = new AvaloniaExitDialogView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("es-ES"));
        ExitDialogWindow lightWindow = lightView.CreateWindow(UITheme.Light);
        lightWindow.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(LocalizationConstants.ExitTitleEs, lightWindow.TitleText.Text);
        Assert.Equal(LocalizationConstants.ExitBodyEs, lightWindow.BodyText.Text);
        Assert.False(lightWindow.UpsStateSummaryCard.IsVisible);

        using (WriteableBitmap? lightFrame = lightWindow.CaptureRenderedFrame())
        {
            Assert.NotNull(lightFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                lightFrame,
                new PixelRect(0, 0, lightFrame.PixelSize.Width, lightFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(LightThemeTokens.Palette.Surface));
        }

        window.Close();
        lightWindow.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void ExitDialogWindow_ButtonClicksAndEscape_ReturnExpectedExitDialogResult()
    {
        var view = new AvaloniaExitDialogView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        ExitDialogWindow keepRunningWin = view.CreateWindow(UITheme.Dark);
        keepRunningWin.Show();
        Dispatcher.UIThread.RunJobs();
        keepRunningWin.KeepRunningButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(ExitDialogResult.Cancel, keepRunningWin.Result);
        Assert.False(keepRunningWin.IsVisible);

        ExitDialogWindow closeWin = view.CreateWindow(UITheme.Dark);
        closeWin.Show();
        Dispatcher.UIThread.RunJobs();
        closeWin.CloseButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(ExitDialogResult.Close, closeWin.Result);
        Assert.False(closeWin.IsVisible);

        ExitDialogWindow escWin = view.CreateWindow(UITheme.Dark);
        escWin.Show();
        Dispatcher.UIThread.RunJobs();
        escWin.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(ExitDialogResult.Cancel, escWin.Result);
        Assert.False(escWin.IsVisible);
    }

    [AvaloniaFact]
    public void AvaloniaExitDialogView_DisabledOrMocked_ReturnsExpectedResultWithoutWindow()
    {
        var disabledView = new AvaloniaExitDialogView(
            new VoltTrayResourceCoordinator(),
            enableNativeDialog: false);
        Assert.Equal(ExitDialogResult.Cancel, disabledView.Show(UITheme.Dark));

        disabledView.MockDialogHandler = _ => ExitDialogResult.Pause;
        Assert.Equal(ExitDialogResult.Pause, disabledView.Show(UITheme.Light));
    }

    [AvaloniaFact]
    public void ExitDialogWindow_InteractiveButtonsAndWindow_ExposeAccessibilityNames()
    {
        var view = new AvaloniaExitDialogView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        ExitDialogWindow window = view.CreateWindow(UITheme.Dark);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.KeepRunningButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.CloseButton)));

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }
}
