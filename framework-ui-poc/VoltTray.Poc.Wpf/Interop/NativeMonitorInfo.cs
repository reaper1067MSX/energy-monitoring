using System.Runtime.InteropServices;

namespace VoltTray.Poc.Wpf.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct NativeMonitorInfo
{
    public uint Size;
    public NativeRect Monitor;
    public NativeRect WorkArea;
    public uint Flags;
}
