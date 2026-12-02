using System.Runtime.InteropServices;

namespace VoltTray.Poc.Baseline.Interop;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct Win32NativeWindowClassEx
{
    public uint Size;
    public uint Style;
    public delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> WndProc;
    public int ClsExtra;
    public int WndExtra;
    public nint Instance;
    public nint Icon;
    public nint Cursor;
    public nint Background;
    public char* MenuName;
    public char* ClassName;
    public nint IconSm;
}
