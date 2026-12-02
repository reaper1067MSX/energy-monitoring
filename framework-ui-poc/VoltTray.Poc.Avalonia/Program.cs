using Avalonia;
using VoltTray.Poc.Shared.Benchmark;

namespace VoltTray.Poc.Avalonia;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (!BenchmarkRunnerOptions.TryParse(args, out BenchmarkRunnerOptions options, out string? error))
        {
            Console.Error.WriteLine(error);
            return 1;
        }

        IReadOnlyList<Win32RenderingMode> renderingModes = options.RenderMode == PocRenderMode.Software
            ? [Win32RenderingMode.Software]
            : [Win32RenderingMode.AngleEgl, Win32RenderingMode.Software];

        return AppBuilder.Configure(() => new App(options))
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                RenderingMode = renderingModes
            })
            .StartWithClassicDesktopLifetime(args);
    }
}
