using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(VoltTray.UiTests.HeadlessTestApp))]

namespace VoltTray.UiTests;

public sealed class HeadlessTestApp : Application
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<HeadlessTestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
