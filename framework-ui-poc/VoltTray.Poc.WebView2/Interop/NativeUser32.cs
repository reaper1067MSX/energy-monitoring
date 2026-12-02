using System.Runtime.InteropServices;

namespace VoltTray.Poc.WebView2.Interop;

internal static partial class NativeUser32
{
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DestroyIcon(IntPtr hIcon);
}
