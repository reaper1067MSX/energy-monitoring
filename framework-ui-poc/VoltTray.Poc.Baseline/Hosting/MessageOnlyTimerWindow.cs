using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using VoltTray.Poc.Baseline.Interop;

namespace VoltTray.Poc.Baseline.Hosting;

internal sealed unsafe class MessageOnlyTimerWindow : IDisposable
{
    private const nuint TimerId = 1;
    private static readonly ConcurrentDictionary<nint, MessageOnlyTimerWindow> Instances = new();
    private static int s_nextId;

    [ThreadStatic]
    private static MessageOnlyTimerWindow? t_creating;

    private readonly Action _onTick;
    private readonly string _className;
    private nint _hwnd;
    private nint _hInstance;
    private bool _timerActive;

    public MessageOnlyTimerWindow(int intervalMs, Action onTick)
    {
        ArgumentNullException.ThrowIfNull(onTick);
        _onTick = onTick;
        int instanceId = Interlocked.Increment(ref s_nextId);
        _className = string.Create(CultureInfo.InvariantCulture, $"VoltTray_PocBaselineTimer_{Environment.ProcessId}_{instanceId}");
        _hInstance = Win32User32Methods.GetModuleHandleW(null);

        fixed (char* classPtr = _className)
        {
            var wcx = new Win32NativeWindowClassEx
            {
                Size = (uint)sizeof(Win32NativeWindowClassEx),
                WndProc = &StaticWndProc,
                Instance = _hInstance,
                ClassName = classPtr
            };

            Win32User32Methods.RegisterClassExW(ref wcx);

            t_creating = this;
            try
            {
                _hwnd = Win32User32Methods.CreateWindowExW(
                    0,
                    classPtr,
                    classPtr,
                    0,
                    0,
                    0,
                    0,
                    0,
                    Win32Constants.HwndMessage,
                    0,
                    _hInstance,
                    0);
            }
            finally
            {
                t_creating = null;
            }
        }

        if (_hwnd == 0)
        {
            throw new InvalidOperationException($"Failed to create message-only timer window (Win32 error {Marshal.GetLastWin32Error()}).");
        }

        Instances[_hwnd] = this;
        nuint timerResult = Win32User32Methods.SetTimer(_hwnd, TimerId, (uint)Math.Max(1, intervalMs), 0);
        if (timerResult == 0)
        {
            throw new InvalidOperationException($"Failed to start Win32 timer (Win32 error {Marshal.GetLastWin32Error()}).");
        }

        _timerActive = true;
    }

    public void Dispose()
    {
        if (_hwnd != 0)
        {
            if (_timerActive)
            {
                Win32User32Methods.KillTimer(_hwnd, TimerId);
                _timerActive = false;
            }

            Instances.TryRemove(_hwnd, out _);
            Win32User32Methods.DestroyWindow(_hwnd);
            _hwnd = 0;

            fixed (char* classPtr = _className)
            {
                Win32User32Methods.UnregisterClassW(classPtr, _hInstance);
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint StaticWndProc(nint hWnd, uint msg, nuint wParam, nint lParam)
    {
        if (!Instances.TryGetValue(hWnd, out MessageOnlyTimerWindow? instance) && t_creating is not null)
        {
            instance = t_creating;
            Instances[hWnd] = instance;
        }

        if (instance is not null && msg == Win32Constants.WmTimer && wParam == TimerId)
        {
            instance._onTick();
            return 0;
        }

        return Win32User32Methods.DefWindowProcW(hWnd, msg, wParam, lParam);
    }
}
