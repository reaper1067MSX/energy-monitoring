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
using VoltTray.UI.Models;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tokens.Themes;
using VoltTray.UI.Tray;

namespace VoltTray.UiTests;

public sealed class ContextMenuWindowTests
{
    [AvaloniaFact]
    public void ContextMenuWindow_RendersDarkAndLightSurfaces_With232PxWidth_And32PxRows()
    {
        var view = new AvaloniaContextMenuView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));

        ContextMenuWindow darkWindow = view.CreateWindow(new ContextMenuState(
            IsPaused: false,
            IsBeeperMuted: false,
            IsTestInProgress: false,
            IsDarkTheme: true,
            IsCompactIconMode: false,
            ModelName: "Forza NT-2401PRO",
            StatusSummary: "Online · 100%"));
        darkWindow.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(LayoutTokens.MenuWidth, darkWindow.Bounds.Width, precision: 1);
        Assert.Equal(LayoutTokens.MenuItemHeight, darkWindow.OpenButton.Bounds.Height, precision: 1);
        Assert.Equal(LayoutTokens.MenuItemHeight, darkWindow.ExitButton.Bounds.Height, precision: 1);
        Assert.True(darkWindow.MenuHeaderStrip.IsVisible);
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.OpenButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.UsbMonitoringButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.BatteryTestButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.MuteAlarmButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.DarkModeButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.CompactIconButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.SettingsButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.ExitButton)));

        using (WriteableBitmap? darkFrame = darkWindow.CaptureRenderedFrame())
        {
            Assert.NotNull(darkFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                darkFrame,
                new PixelRect(0, 0, darkFrame.PixelSize.Width, darkFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(DarkThemeTokens.Palette.Surface));
        }

        ContextMenuWindow lightWindow = view.CreateWindow(new ContextMenuState(
            IsPaused: false,
            IsBeeperMuted: true,
            IsTestInProgress: false,
            IsDarkTheme: false,
            IsCompactIconMode: true));
        lightWindow.Show();
        Dispatcher.UIThread.RunJobs();

        using (WriteableBitmap? lightFrame = lightWindow.CaptureRenderedFrame())
        {
            Assert.NotNull(lightFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                lightFrame,
                new PixelRect(0, 0, lightFrame.PixelSize.Width, lightFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(LightThemeTokens.Palette.Surface));
        }

        darkWindow.Close();
        lightWindow.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void ContextMenuWindow_ButtonClicksAndEscape_ReturnExpectedActionAndClose()
    {
        var view = new AvaloniaContextMenuView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("en-US"));
        var state = new ContextMenuState(false, false, false);

        AssertClickAction(view, state, w => w.OpenButton, ContextMenuAction.Open);
        AssertClickAction(view, state, w => w.UsbMonitoringButton, ContextMenuAction.ToggleUsbMonitoring);
        AssertClickAction(view, state, w => w.BatteryTestButton, ContextMenuAction.BatteryTest);
        AssertClickAction(view, state, w => w.MuteAlarmButton, ContextMenuAction.ToggleBeeper);
        AssertClickAction(view, state, w => w.DarkModeButton, ContextMenuAction.ToggleTheme);
        AssertClickAction(view, state, w => w.CompactIconButton, ContextMenuAction.ToggleIconMode);
        AssertClickAction(view, state, w => w.SettingsButton, ContextMenuAction.Settings);
        AssertClickAction(view, state, w => w.ExitButton, ContextMenuAction.Exit);

        ContextMenuWindow escWindow = view.CreateWindow(state);
        escWindow.Show();
        Dispatcher.UIThread.RunJobs();
        escWindow.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(ContextMenuAction.None, escWindow.SelectedAction);
        Assert.False(escWindow.IsVisible);
    }

    [AvaloniaFact]
    public void ContextMenuWindow_DisablesBatteryTestWhenInProgress_AndLocalizesSpanish()
    {
        var view = new AvaloniaContextMenuView(
            new VoltTrayResourceCoordinator(),
            cultureProvider: () => CultureInfo.GetCultureInfo("es-ES"));

        ContextMenuWindow window = view.CreateWindow(new ContextMenuState(
            IsPaused: true,
            IsBeeperMuted: true,
            IsTestInProgress: true,
            IsDarkTheme: true,
            IsCompactIconMode: true));
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(window.BatteryTestButton.IsEnabled);
        Assert.Equal("Abrir VoltTray", AutomationProperties.GetName(window.OpenButton));
        Assert.Equal("Salir de VoltTray", AutomationProperties.GetName(window.ExitButton));

        window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void AvaloniaContextMenuView_ShowAsync_SupportsDisabledAndMockedModes()
    {
        var view = new AvaloniaContextMenuView(
            new VoltTrayResourceCoordinator(),
            enableNativeMenu: false);
        var state = new ContextMenuState(false, false, false);

        ContextMenuAction? disabledResult = null;
        view.ShowAsync(state, action => disabledResult = action);
        Assert.Equal(ContextMenuAction.None, disabledResult);

        view.MockMenuHandler = _ => ContextMenuAction.ToggleTheme;
        ContextMenuAction? mockedResult = null;
        view.ShowAsync(state, action => mockedResult = action);
        Assert.Equal(ContextMenuAction.ToggleTheme, mockedResult);
    }

    private static void AssertClickAction(
        AvaloniaContextMenuView view,
        ContextMenuState state,
        Func<ContextMenuWindow, Button> buttonSelector,
        ContextMenuAction expectedAction)
    {
        ContextMenuWindow window = view.CreateWindow(state);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        buttonSelector(window).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(expectedAction, window.SelectedAction);
        Assert.False(window.IsVisible);
    }
}
