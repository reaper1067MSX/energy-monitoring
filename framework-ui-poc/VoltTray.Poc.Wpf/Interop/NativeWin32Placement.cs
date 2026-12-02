using System.Runtime.InteropServices;
using System.Windows;

namespace VoltTray.Poc.Wpf.Interop;

internal static partial class NativeWin32Placement
{
    private const uint MonitorDefaultToNearest = 2;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out NativePoint point);

    [LibraryImport("user32.dll")]
    private static partial IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfoW(IntPtr hMonitor, ref NativeMonitorInfo monitorInfo);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial IntPtr FindWindowW(string lpClassName, string? lpWindowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyIcon(IntPtr hIcon);

    internal static bool HasShellTrayWindow() => FindWindowW("Shell_TrayWnd", null) != IntPtr.Zero;

    public static unsafe Rect GetCurrentMonitorWorkAreaDip(double dpiScaleX, double dpiScaleY)
    {
        if (GetCursorPos(out NativePoint cursor))
        {
            IntPtr hMon = MonitorFromPoint(cursor, MonitorDefaultToNearest);
            if (hMon != IntPtr.Zero)
            {
                var info = new NativeMonitorInfo { Size = (uint)sizeof(NativeMonitorInfo) };
                if (GetMonitorInfoW(hMon, ref info))
                {
                    double sx = dpiScaleX > 0.0 ? dpiScaleX : 1.0;
                    double sy = dpiScaleY > 0.0 ? dpiScaleY : 1.0;
                    return new Rect(
                        info.WorkArea.Left / sx,
                        info.WorkArea.Top / sy,
                        (info.WorkArea.Right - info.WorkArea.Left) / sx,
                        (info.WorkArea.Bottom - info.WorkArea.Top) / sy);
                }
            }
        }

        return SystemParameters.WorkArea;
    }
}
