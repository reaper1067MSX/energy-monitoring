using System.Runtime.InteropServices;

namespace VoltTray.Poc.Wpf.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct NativeRect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}
