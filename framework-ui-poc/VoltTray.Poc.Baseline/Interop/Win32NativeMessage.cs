using System.Runtime.InteropServices;

namespace VoltTray.Poc.Baseline.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct Win32NativeMessage
{
    public nint Hwnd;
    public uint Message;
    public nuint WParam;
    public nint LParam;
    public uint Time;
    public int PointX;
    public int PointY;
    public uint Private;
}
