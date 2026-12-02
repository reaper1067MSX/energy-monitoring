using System.Security;
using Microsoft.Win32;
using VoltTray.UI.Popover;
using VoltTray.UI.Tokens;
using Windows.Win32;
using Windows.Win32.System.Power;

namespace VoltTray.UI.Hosting;

internal sealed class Win32TransparencyStatusProvider : ITransparencyStatusProvider
{
    public bool IsTransparencyEnabled()
    {
        if (!ReadRegistryTransparencyPreference())
        {
            return false;
        }

        return !IsBatterySaverActive();
    }

    private static bool ReadRegistryTransparencyPreference()
    {
        try
        {
            using RegistryKey? personalize = Registry.CurrentUser.OpenSubKey(
                LocalizationConstants.RegistryPersonalizePath,
                writable: false);
            object? value = personalize?.GetValue(PopoverLayoutConstants.Win32TransparencyRegistryValue);
            return value is not int intValue || intValue != 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            return true;
        }
    }

    private static bool IsBatterySaverActive()
    {
        try
        {
            if (PInvoke.GetSystemPowerStatus(out SYSTEM_POWER_STATUS status))
            {
                return status.SystemStatusFlag == PopoverLayoutConstants.BatterySaverActiveFlag;
            }
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            return false;
        }

        return false;
    }
}
