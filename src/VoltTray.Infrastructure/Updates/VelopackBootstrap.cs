namespace VoltTray.Infrastructure.Updates;

/// <summary>
/// Handles Velopack first-run migration hooks before single-instance mutex acquisition.
/// </summary>
public static class VelopackBootstrap
{
    public static void OnFirstRun()
    {
        InnoMigrationHelper.TryUninstallLegacyInnoSetup();
    }
}
