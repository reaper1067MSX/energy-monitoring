using Velopack;

namespace VoltTray.Infrastructure.Updates;

/// <summary>
/// Executes Velopack startup lifecycle hooks before single-instance mutex acquisition.
/// </summary>
public static class VelopackBootstrap
{
    public static void Run()
    {
        VelopackApp.Build()
            .OnFirstRun(_ => InnoMigrationHelper.TryUninstallLegacyInnoSetup())
            .Run();
    }
}
