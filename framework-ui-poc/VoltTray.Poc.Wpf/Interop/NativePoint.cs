using System.Runtime.InteropServices;

namespace VoltTray.Poc.Wpf.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct NativePoint
{
    public int X;
    public int Y;
}
