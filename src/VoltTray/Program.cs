using Velopack;
using VoltTray.Hosting;
using VoltTray.Infrastructure.Updates;

namespace VoltTray;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        VelopackApp.Build()
            .OnFirstRun(_ => VelopackBootstrap.OnFirstRun())
            .Run();
        ApplicationLaunchOptions options = ApplicationOptionsParser.Parse(args);
        IApplicationModeStrategy strategy = new ApplicationModeStrategyFactory().Create(options);
        return strategy.Execute();
    }
}
