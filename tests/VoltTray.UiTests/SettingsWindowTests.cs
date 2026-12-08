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
using VoltTray.Core.Telemetry;
using VoltTray.Shared;
using VoltTray.UI.Models;
using VoltTray.UI.Settings;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tokens.Themes;

namespace VoltTray.UiTests;

public sealed class SettingsWindowTests
{
    [AvaloniaFact]
    public void AvaloniaSettingsView_IsLazyAtStartup_RendersDarkAndLight_AndReleasesOnCloseAndDispose()
    {
        using var view = new AvaloniaSettingsView(
            new VoltTrayResourceCoordinator(),
            enableNativeWindow: true);

        Assert.False(view.HasActiveWindow);
        Assert.Null(view.CurrentWindow);
        Assert.Null(view.CurrentViewModel);

        view.Show(CreateContext(theme: UITheme.Dark));
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.HasActiveWindow);
        SettingsWindow darkWindow = view.CurrentWindow!;
        Assert.Equal(LayoutTokens.SettingsWidth, darkWindow.Bounds.Width, precision: 1);
        Assert.True(darkWindow.CanResize);
        Assert.Equal(LayoutTokens.SettingsMinWidth, darkWindow.MinWidth, precision: 1);
        Assert.Equal(LayoutTokens.SettingsMinHeight, darkWindow.MinHeight, precision: 1);
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.ModelComboBox)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.SaveButton)));
        Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(darkWindow.CancelButton)));

        using (WriteableBitmap? darkFrame = darkWindow.CaptureRenderedFrame())
        {
            Assert.NotNull(darkFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                darkFrame,
                new PixelRect(0, 0, darkFrame.PixelSize.Width, darkFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(DarkThemeTokens.Palette.Surface));
        }

        // Second Show() activates existing window without allocating a second instance.
        view.Show(CreateContext(theme: UITheme.Dark));
        Dispatcher.UIThread.RunJobs();
        Assert.Same(darkWindow, view.CurrentWindow);

        Assert.NotNull(darkWindow.CancelButton.Command);
        darkWindow.CancelButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.HasActiveWindow);
        Assert.Null(view.CurrentWindow);
        Assert.Null(view.CurrentViewModel);

        view.Show(CreateContext(theme: UITheme.Light));
        Dispatcher.UIThread.RunJobs();
        SettingsWindow lightWindow = view.CurrentWindow!;
        using (WriteableBitmap? lightFrame = lightWindow.CaptureRenderedFrame())
        {
            Assert.NotNull(lightFrame);
            List<Color> pixels = FramebufferPixelReader.ReadRegionPixels(
                lightFrame,
                new PixelRect(0, 0, lightFrame.PixelSize.Width, lightFrame.PixelSize.Height));
            Assert.Contains(pixels, px => px == Color.Parse(LightThemeTokens.Palette.Surface));
        }

        view.Dispose();
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.HasActiveWindow);
        Assert.Null(view.CurrentWindow);
    }

    [AvaloniaFact]
    public void SettingsWindow_RestartBanner_ErrorBanner_AndEscapeClose_BehaveCorrectly()
    {
        using var view = new AvaloniaSettingsView(
            new VoltTrayResourceCoordinator(),
            enableNativeWindow: true);

        bool shouldFailSave = true;
        UserSettings? persisted = null;
        view.Show(CreateContext(
            currentSettings: new UserSettings(SelectedModel: UpsModelPreset.ForzaNt2401Pro),
            activeRuntimeModel: UpsModelPreset.ForzaNt2401Pro,
            applyAndPersist: candidate =>
            {
                if (shouldFailSave)
                {
                    return Result<UserSettings>.Failure(
                        new DomainError("settings.save_failed", "Startup key write denied", ErrorCategory.UnexpectedSystem));
                }

                persisted = candidate;
                return Result<UserSettings>.Success(candidate);
            }));
        Dispatcher.UIThread.RunJobs();

        SettingsWindow window = view.CurrentWindow!;
        SettingsViewModel vm = view.CurrentViewModel!;
        Assert.False(window.RestartRequiredBanner.IsVisible);
        Assert.False(window.ErrorBanner.IsVisible);

        vm.SelectedModelIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.RestartRequiredBanner.IsVisible);

        // Save failure surfaces inline error and keeps window open.
        Assert.NotNull(window.SaveButton.Command);
        window.SaveButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ErrorBanner.IsVisible);
        Assert.True(view.HasActiveWindow);

        // Save success persists and closes window.
        shouldFailSave = false;
        window.SaveButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.HasActiveWindow);
        Assert.NotNull(persisted);
        Assert.Equal(UpsModelPreset.ForzaFx2200Lcd, persisted.SelectedModel);

        // Escape key dismisses open window.
        view.Show(CreateContext());
        Dispatcher.UIThread.RunJobs();
        view.CurrentWindow!.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(view.HasActiveWindow);
    }

    private static SettingsRequestContext CreateContext(
        UserSettings? currentSettings = null,
        UpsModelPreset activeRuntimeModel = UpsModelPreset.ForzaNt2401Pro,
        UITheme theme = UITheme.Dark,
        Func<UserSettings, Result<UserSettings>>? applyAndPersist = null)
    {
        return new SettingsRequestContext(
            CurrentSettings: currentSettings ?? new UserSettings(),
            ActiveRuntimeModel: activeRuntimeModel,
            ActiveTheme: theme,
            ApplyAndPersistSettings: applyAndPersist ?? (settings => Result<UserSettings>.Success(settings)),
            Culture: CultureInfo.GetCultureInfo("en-US"));
    }
}
