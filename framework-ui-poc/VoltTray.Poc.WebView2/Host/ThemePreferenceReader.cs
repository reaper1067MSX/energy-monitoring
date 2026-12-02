using Microsoft.Win32;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.WebView2.Host;

internal static class ThemePreferenceReader
{
    private const string RegistryPersonalizePath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";
    private const string SystemUsesLightThemeValue = "SystemUsesLightTheme";

    public static PocThemeMode GetAppTheme() =>
        ReadFlag(AppsUseLightThemeValue, defaultValue: false) ? PocThemeMode.Light : PocThemeMode.Dark;

    public static bool IsLightTaskbar() =>
        ReadFlag(SystemUsesLightThemeValue, defaultValue: false);

    private static bool ReadFlag(string valueName, bool defaultValue)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryPersonalizePath);
            if (key?.GetValue(valueName) is int flag)
            {
                return flag != 0;
            }
        }
        catch
        {
            // Headless / restricted registry fallback.
        }

        return defaultValue;
    }
}
