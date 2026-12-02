using System.Runtime.InteropServices;

namespace VoltTray.Poc.Baseline.Interop;

internal static partial class Win32User32Methods
{
    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial int GetMessageW(
        out Win32NativeMessage message,
        nint hWnd,
        uint filterMin,
        uint filterMax);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PeekMessageW(
        out Win32NativeMessage message,
        nint hWnd,
        uint filterMin,
        uint filterMax,
        uint removeMsg);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TranslateMessage(ref Win32NativeMessage message);

    [LibraryImport("user32.dll")]
    internal static partial nint DispatchMessageW(ref Win32NativeMessage message);

    [LibraryImport("user32.dll")]
    internal static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial nint SendMessageW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UpdateWindow(nint hWnd);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool EnumWindows(
        delegate* unmanaged[Stdcall]<nint, nint, int> enumFunc,
        nint lParam);

    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static unsafe partial int GetClassNameW(nint hWnd, char* className, int maxCount);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial nuint SetTimer(nint hWnd, nuint idEvent, uint elapseMs, nint timerProc);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool KillTimer(nint hWnd, nuint idEvent);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static unsafe partial ushort RegisterClassExW(ref Win32NativeWindowClassEx windowClass);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool UnregisterClassW(char* className, nint instance);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static unsafe partial nint CreateWindowExW(
        uint exStyle,
        char* className,
        char* windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        nint parent,
        nint menu,
        nint instance,
        nint param);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    internal static partial nint DefWindowProcW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static unsafe partial nint GetModuleHandleW(char* moduleName);
}
