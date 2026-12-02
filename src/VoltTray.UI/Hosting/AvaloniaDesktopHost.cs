using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace VoltTray.UI.Hosting;

public static class AvaloniaDesktopHost
{
    public static int Run(Func<Action<int>, IDisposable> startSession)
    {
        ArgumentNullException.ThrowIfNull(startSession);

        IDisposable? session = null;
        return AppBuilder.Configure<VoltTrayAvaloniaApp>()
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
            .With(new Win32PlatformOptions
            {
                RenderingMode = [Win32RenderingMode.Software],
                DpiAwareness = Win32DpiAwareness.PerMonitorDpiAware
            })
            .StartWithClassicDesktopLifetime([], desktop =>
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                desktop.Startup += (_, _) =>
                {
                    session = startSession(exitCode =>
                    {
                        if (Dispatcher.UIThread.CheckAccess())
                        {
                            desktop.Shutdown(exitCode);
                        }
                        else
                        {
                            Dispatcher.UIThread.Post(() => desktop.Shutdown(exitCode));
                        }
                    });
                };
                desktop.Exit += (_, _) =>
                {
                    session?.Dispose();
                    session = null;
                };
            });
    }
}
