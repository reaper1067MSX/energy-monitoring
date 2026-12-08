using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using VoltTray.Core.Safety;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Models;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UiTests;

public sealed class CriticalAlertWindowTests
{
    [AvaloniaFact]
    public void CriticalShutdownAlertWindow_Renders420Px_NeutralInputAndLoad_WarningBattery_AndFiresActions()
    {
        using var view = new AvaloniaCriticalAlertView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"),
            enableNativeWindow: true);

        int postponeCount = 0;
        int shutdownNowCount = 0;
        view.OnPostponeRequested += () => postponeCount++;
        view.OnShutdownNowRequested += () => shutdownNowCount++;

        var context = new CriticalAlertContext(
            new PreShutdownWarningState(IsActive: true, SecondsRemaining: 54, TotalSeconds: 60, Reason: "Critical battery"),
            UITheme.Dark,
            InputVoltageAc: 0.0,
            BatteryPercentage: 15,
            LoadPercentage: 22,
            ActiveLoadWatts: 264);

        view.UpdateWarning(context);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.IsVisible);
        CriticalShutdownAlertWindow window = view.CurrentWindow!;
        Assert.Equal(LayoutTokens.CriticalAlertWidth, window.Width);
        Assert.Equal("00:54", window.CountdownText.Text);
        Assert.Equal(90.0, window.CountdownProgressBar.Value, precision: 1);

        var inputBrush = Assert.IsAssignableFrom<ISolidColorBrush>(window.InputAcValueText.Foreground);
        var loadBrush = Assert.IsAssignableFrom<ISolidColorBrush>(window.ActiveLoadValueText.Foreground);
        var batteryBrush = Assert.IsAssignableFrom<ISolidColorBrush>(window.BatteryValueText.Foreground);
        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.Text), inputBrush.Color);
        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.Text), loadBrush.Color);
        Assert.Equal(Color.Parse(DarkThemeTokens.Palette.Warning), batteryBrush.Color);

        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.PostponeButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(window.ShutdownNowButton)));

        using (WriteableBitmap? darkFrame = window.CaptureRenderedFrame())
        {
            Assert.NotNull(darkFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                darkFrame,
                new PixelRect(0, 0, darkFrame.PixelSize.Width, darkFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(DarkThemeTokens.Palette.Surface));
        }

        window.PostponeButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, postponeCount);
        Assert.False(view.IsVisible);

        view.UpdateWarning(context with { Theme = UITheme.Light });
        Dispatcher.UIThread.RunJobs();
        CriticalShutdownAlertWindow lightWindow = view.CurrentWindow!;
        using (WriteableBitmap? lightFrame = lightWindow.CaptureRenderedFrame())
        {
            Assert.NotNull(lightFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                lightFrame,
                new PixelRect(0, 0, lightFrame.PixelSize.Width, lightFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(LightThemeTokens.Palette.Surface));
        }

        lightWindow.ShutdownNowButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, shutdownNowCount);
        Assert.False(view.IsVisible);
    }

    [AvaloniaFact]
    public void CriticalShutdownAlertWindow_DryRunMode_UsesDisabledShutdownCopy_AndDoesNotPromiseAutoShutdown()
    {
        using var view = new AvaloniaCriticalAlertView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"),
            enableNativeWindow: true);

        var context = new CriticalAlertContext(
            new PreShutdownWarningState(IsActive: true, SecondsRemaining: 42, TotalSeconds: 60, Reason: "Critical battery"),
            UITheme.Dark,
            InputVoltageAc: 0.0,
            BatteryPercentage: 18,
            LoadPercentage: 20,
            ActiveLoadWatts: 240,
            IsDryRun: true);

        view.UpdateWarning(context);
        Dispatcher.UIThread.RunJobs();

        CriticalShutdownAlertWindow window = view.CurrentWindow!;
        Assert.Equal(LocalizationConstants.CriticalAlertDryRunTitleEn, window.TitleText.Text);
        Assert.Equal(LocalizationConstants.CriticalAlertDryRunSubtitleEn, window.SubtitleText.Text);
        Assert.Equal(LocalizationConstants.CriticalAlertDryRunActionEn, window.ShutdownNowButton.Content);

        view.Dismiss();
        Dispatcher.UIThread.RunJobs();
    }
}
