using System.Security;
using Microsoft.Win32;
using VoltTray.Core.Diagnostics;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Tray;

/// <summary>
/// Reads Windows theme preferences cleanly: AppsUseLightTheme for app surfaces
/// (Popover/ExitDialog) and SystemUsesLightTheme for taskbar tray glyphs.
/// </summary>
public static class WindowsThemeDetector
{
    public static UITheme GetAppTheme()
        => GetAppTheme(diagnosticSink: null);

    public static UITheme GetAppTheme(ITelemetryDiagnosticSink? diagnosticSink)
    {
        return ReadPersonalizeFlag(LocalizationConstants.AppsUseLightThemeValue, defaultValue: false, diagnosticSink)
            ? UITheme.Light
            : UITheme.Dark;
    }

    public static bool IsLightTaskbar()
        => IsLightTaskbar(diagnosticSink: null);

    public static bool IsLightTaskbar(ITelemetryDiagnosticSink? diagnosticSink)
    {
        return ReadPersonalizeFlag(LocalizationConstants.SystemUsesLightThemeValue, defaultValue: false, diagnosticSink);
    }

    private static bool ReadPersonalizeFlag(
        string valueName,
        bool defaultValue,
        ITelemetryDiagnosticSink? diagnosticSink)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(LocalizationConstants.RegistryPersonalizePath);
            if (key?.GetValue(valueName) is int flag)
            {
                return flag != 0;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"WindowsThemeDetector.ReadPersonalizeFlag({valueName}) failed: {ex.GetType().Name}: {ex.Message}");
        }

        return defaultValue;
    }
}
