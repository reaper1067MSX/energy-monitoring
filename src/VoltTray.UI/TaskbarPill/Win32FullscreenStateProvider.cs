using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Shell;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;

namespace VoltTray.UI.TaskbarPill;

internal sealed class Win32FullscreenStateProvider : IFullscreenStateProvider
{
    public unsafe bool IsFullscreenActive()
    {
        try
        {
            if (PInvoke.SHQueryUserNotificationState(out QUERY_USER_NOTIFICATION_STATE state).Succeeded &&
                (state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN ||
                 state == QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE))
            {
                return true;
            }

            return IsForegroundWindowCoveringTaskbarMonitor();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
        {
            // Headless or unsupported OS environment fallback.
        }

        return false;
    }

    internal static bool CoversMonitor(ViewRect foregroundRect, ViewRect monitorRect, string? windowClassName)
    {
        if (IsIgnoredShellOrAppClass(windowClassName))
        {
            return false;
        }

        return foregroundRect.Width > 0 &&
               foregroundRect.Height > 0 &&
               foregroundRect.Left <= monitorRect.Left &&
               foregroundRect.Top <= monitorRect.Top &&
               foregroundRect.Right >= monitorRect.Right &&
               foregroundRect.Bottom >= monitorRect.Bottom;
    }

    private static unsafe bool IsForegroundWindowCoveringTaskbarMonitor()
    {
        HWND fg = PInvoke.GetForegroundWindow();
        if (fg.IsNull)
        {
            return false;
        }

        string? fgClass = ReadWindowClassName(fg);
        if (IsIgnoredShellOrAppClass(fgClass))
        {
            return false;
        }

        HWND shellTray;
        fixed (char* pClass = Win32UiConstants.ShellTrayWndClass)
        {
            shellTray = PInvoke.FindWindow(new PCWSTR(pClass), default);
        }

        if (!shellTray.IsNull && fg == shellTray)
        {
            return false;
        }

        HMONITOR hMonitor = !shellTray.IsNull
            ? PInvoke.MonitorFromWindow(shellTray, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY)
            : PInvoke.MonitorFromWindow(fg, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);

        var monitorInfo = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (!PInvoke.GetMonitorInfo(hMonitor, ref monitorInfo))
        {
            return false;
        }

        if (!PInvoke.GetWindowRect(fg, out RECT fgRect))
        {
            return false;
        }

        var foregroundBounds = new ViewRect(fgRect.left, fgRect.top, fgRect.right, fgRect.bottom);
        var monitorBounds = new ViewRect(
            monitorInfo.rcMonitor.left,
            monitorInfo.rcMonitor.top,
            monitorInfo.rcMonitor.right,
            monitorInfo.rcMonitor.bottom);

        return CoversMonitor(foregroundBounds, monitorBounds, fgClass);
    }

    private static unsafe string? ReadWindowClassName(HWND hwnd)
    {
        char* buffer = stackalloc char[Win32UiConstants.ClassNameBufferLength];
        int length = PInvoke.GetClassName(hwnd, new PWSTR(buffer), Win32UiConstants.ClassNameBufferLength);
        return length > 0 ? new string(buffer, 0, length) : null;
    }

    private static bool IsIgnoredShellOrAppClass(string? className)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return false;
        }

        return className.Equals(Win32UiConstants.ProgmanWindowClass, StringComparison.OrdinalIgnoreCase) ||
               className.Equals(Win32UiConstants.WorkerWWindowClass, StringComparison.OrdinalIgnoreCase) ||
               className.Equals(Win32UiConstants.ShellTrayWndClass, StringComparison.OrdinalIgnoreCase) ||
               className.Equals(Win32UiConstants.SecondaryShellTrayWndClass, StringComparison.OrdinalIgnoreCase) ||
               className.Equals(Win32UiConstants.TaskbarPillWindowClass, StringComparison.OrdinalIgnoreCase) ||
               className.Equals(Win32UiConstants.PopoverWindowClass, StringComparison.OrdinalIgnoreCase) ||
               className.Equals(Win32UiConstants.TrayHostWindowClass, StringComparison.OrdinalIgnoreCase);
    }
}
