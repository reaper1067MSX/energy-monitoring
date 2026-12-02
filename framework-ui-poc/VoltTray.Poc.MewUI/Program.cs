using Aprillz.MewUI;
using VoltTray.Poc.MewUI.Benchmark;
using VoltTray.Poc.MewUI.Charts;
using VoltTray.Poc.MewUI.Tray;
using VoltTray.Poc.MewUI.Views;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;

namespace VoltTray.Poc.MewUI;

internal static class Program
{
#if CHART_ENGINE_MEWCHARTS
    private const string ChartEngineName = "MewCharts";
#elif CHART_ENGINE_SCOTTPLOT
    private const string ChartEngineName = "ScottPlot5";
#else
    private const string ChartEngineName = "Unknown";
#endif

    [STAThread]
    public static int Main(string[] args)
    {
        if (!BenchmarkRunnerOptions.TryParse(args, out BenchmarkRunnerOptions options, out string? error))
        {
            Console.Error.WriteLine(error);
            return 1;
        }

        Win32Platform.Register();
        GdiBackend.Register();

        var provider = SimulatedTelemetryProvider.Create(options.DemoDate);

#if CHART_ENGINE_MEWCHARTS
        IFiveDayChartFactory chartFactory = new MewChartsFiveDayChartFactory();
#else
        IFiveDayChartFactory chartFactory = new ScottPlotFiveDayChartFactory();
#endif

        PopoverView? popover = null;
        using var trayHost = new Win32TrayHost(
            onLeftClick: () =>
            {
                if (popover is null)
                {
                    popover = new PopoverView(provider, options.DemoDate, chartFactory);
                }
                popover.Show();
            },
            onRightClick: () => Application.Shutdown(0));

        ApplicationBuilder builder = Application.Create()
            .UseTheme(ThemeVariant.Dark)
            .WithShutdownMode(ShutdownMode.OnExplicitShutdown)
            .OnStartup(() =>
            {
                if (options.Mode == PocRunMode.Standby)
                {
                    _ = MewUiBenchmarkRunner.RunStandbyAsync(
                        options,
                        provider,
                        trayHost,
                        ChartEngineName,
                        code => Application.Shutdown(code));
                    return;
                }

                popover = new PopoverView(provider, options.DemoDate, chartFactory);

                if (options.Mode == PocRunMode.BenchmarkCycles)
                {
                    _ = MewUiBenchmarkRunner.RunBenchmarkCyclesAsync(
                        options,
                        provider,
                        trayHost,
                        popover,
                        ChartEngineName,
                        code => Application.Shutdown(code));
                    return;
                }

                trayHost.Show(PopoverPresentationBuilder.FormatTrayTooltip(provider.CurrentTelemetry));
                popover.Show();
            });

        builder.Run();
        return 0;
    }
}
