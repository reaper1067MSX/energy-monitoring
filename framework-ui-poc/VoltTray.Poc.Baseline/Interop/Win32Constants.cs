namespace VoltTray.Poc.Baseline.Interop;

internal static class Win32Constants
{
    public const int GetMessageErrorResult = -1;
    public const uint PmRemove = 0x0001;

    public const uint WmQuit = 0x0012;
    public const uint WmTimer = 0x0113;
    public const uint WmMouseMove = 0x0200;
    public const uint WmLButtonDown = 0x0201;
    public const uint WmLButtonUp = 0x0202;

    public const nuint MkLButton = 0x0001;
    public const nint HwndMessage = -3;

    public const int CycleDebounceDrainMs = 365;
    public const int MessagePumpSliceMs = 15;
    public const int ExitCodeFailure = 1;

    public const string PopoverWindowClass = "VoltTray_OptionCPopover";
}
