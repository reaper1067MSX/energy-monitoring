using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;
using VoltTray.Core.Diagnostics;
using VoltTray.UI.Interop;
using VoltTray.UI.Popover;
using VoltTray.UI.Tokens;
using Windows.Win32;
using Windows.Win32.System.Power;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace VoltTray.UI.Hosting;

internal sealed class Win32TransparencyStatusProvider : ITransparencyStatusProvider
{
    private readonly ITelemetryDiagnosticSink? _diagnosticSink;
    private readonly Func<bool>? _highContrastProvider;

    public Win32TransparencyStatusProvider(
        ITelemetryDiagnosticSink? diagnosticSink = null,
        Func<bool>? highContrastProvider = null)
    {
        _diagnosticSink = diagnosticSink;
        _highContrastProvider = highContrastProvider;
    }

    public bool IsTransparencyEnabled()
    {
        if (IsHighContrastEnabled())
        {
            return false;
        }

        if (!ReadRegistryTransparencyPreference())
        {
            return false;
        }

        return !IsBatterySaverActive();
    }

    public unsafe bool IsHighContrastEnabled()
    {
        if (_highContrastProvider is not null)
        {
            return _highContrastProvider();
        }

        try
        {
            var highContrast = new HIGHCONTRASTW
            {
                cbSize = (uint)Marshal.SizeOf<HIGHCONTRASTW>()
            };

            if (PInvoke.SystemParametersInfo(
                SYSTEM_PARAMETERS_INFO_ACTION.SPI_GETHIGHCONTRAST,
                highContrast.cbSize,
                &highContrast,
                0))
            {
                return ((uint)highContrast.dwFlags & Win32UiConstants.HcfHighContrastOn) != 0;
            }
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException or ExternalException)
        {
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"Win32TransparencyStatusProvider.IsHighContrastEnabled failed: {ex.GetType().Name}: {ex.Message}");
        }

        return false;
    }

    private bool ReadRegistryTransparencyPreference()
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
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"Win32TransparencyStatusProvider.ReadRegistryTransparencyPreference failed: {ex.GetType().Name}: {ex.Message}");
            return true;
        }
    }

    private bool IsBatterySaverActive()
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
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"Win32TransparencyStatusProvider.IsBatterySaverActive failed: {ex.GetType().Name}: {ex.Message}");
            return false;
        }

        return false;
    }
}
