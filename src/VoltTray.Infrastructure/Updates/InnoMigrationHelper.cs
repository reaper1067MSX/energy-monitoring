using System.Diagnostics;

namespace VoltTray.Infrastructure.Updates;

/// <summary>
/// Cleans up legacy Inno Setup installations on first Velopack run without touching
/// <c>%LOCALAPPDATA%\VoltTray\</c> user settings or telemetry history.
/// </summary>
internal static class InnoMigrationHelper
{
    public static bool TryUninstallLegacyInnoSetup(IEnumerable<string>? candidateInstallDirectories = null)
    {
        foreach (string dir in candidateInstallDirectories ?? GetDefaultLegacyDirectories())
        {
            if (string.IsNullOrWhiteSpace(dir))
            {
                continue;
            }

            string uninstallerPath = Path.Combine(dir, UpdatesConstants.InnoUninstallerFileName);
            if (!File.Exists(uninstallerPath))
            {
                continue;
            }

            try
            {
                using var proc = Process.Start(new ProcessStartInfo
                {
                    FileName = uninstallerPath,
                    Arguments = UpdatesConstants.InnoSilentUninstallArgs,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });

                proc?.WaitForExit(UpdatesConstants.InnoUninstallTimeoutMs);
                return proc is { HasExited: true, ExitCode: 0 };
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static IEnumerable<string> GetDefaultLegacyDirectories()
    {
        string localPrograms = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localPrograms))
        {
            yield return Path.Combine(localPrograms, "Programs", UpdatesConstants.LegacyInstallSubfolder);
        }

        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(programFiles))
        {
            yield return Path.Combine(programFiles, UpdatesConstants.LegacyInstallSubfolder);
        }
    }
}
