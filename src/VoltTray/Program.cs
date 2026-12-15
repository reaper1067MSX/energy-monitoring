using VoltTray.Hosting;
using VoltTray.Infrastructure.Updates;
using Velopack;

namespace VoltTray;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        VelopackApp.Build()
            .OnFirstRun(_ => VelopackBootstrap.MigrateLegacyInstall())
            .Run();
        ApplicationLaunchOptions options = ApplicationOptionsParser.Parse(args);
        IApplicationModeStrategy strategy = new ApplicationModeStrategyFactory().Create(options);
        return strategy.Execute();
    }
}
