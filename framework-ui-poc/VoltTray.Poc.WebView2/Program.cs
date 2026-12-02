using System.Globalization;
using System.Windows.Forms;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.WebView2.Host;

namespace VoltTray.Poc.WebView2;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

        if (!BenchmarkRunnerOptions.TryParse(args, out BenchmarkRunnerOptions options, out string? error))
        {
            Console.Error.WriteLine(error);
            return 1;
        }

        ApplicationConfiguration.Initialize();
        var provider = SimulatedTelemetryProvider.Create(options.DemoDate);
        using var context = new WebView2TrayApplicationContext(options, provider);
        Application.Run(context);
        return context.ExitCode;
    }
}
