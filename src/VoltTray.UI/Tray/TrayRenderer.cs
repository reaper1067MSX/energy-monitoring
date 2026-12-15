using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.Shared;
using VoltTray.UI.Atoms;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens.Primitives;

namespace VoltTray.UI.Tray;

/// <summary>
/// Win32 System Tray Icon renderer coordinating Shell_NotifyIconW,
/// atomic HICON swapping, SystemUsesLightTheme detection, and TaskbarCreated recovery.
/// </summary>
public sealed class TrayRenderer : ITrayIconView, ITrayBalloonPort
{
    private readonly ITrayIconRasterizer _rasterizer;
    private readonly INativeIconFactory _iconFactory;
    private readonly Func<bool> _isLightTaskbarProvider;
    private readonly ITelemetryDiagnosticSink? _diagnosticSink;
    private readonly object _lock = new();
    private bool _showTrayIcon;
    private bool _hasUpdateAvailable;
    private UpsOperationalState _lastIconState;
    private int _lastBatteryPct;
    private int _lastDpi = LayoutTokens.DefaultDpi;
    private bool _hasRenderedOnce;
    private IntPtr _currentHIcon = IntPtr.Zero;
    private bool _isDisposed;

    private static readonly ConcurrentDictionary<nint, TrayRenderer> Instances = new();

    [ThreadStatic]
    private static TrayRenderer? t_creatingInstance;

    private HWND _hwnd;
    private uint _taskbarCreatedMessage;
    private NOTIFYICONDATAW _nid;
    private bool _iconAdded;
    private Timer? _temporaryBalloonTimer;
    private long _temporaryBalloonGeneration;

    public event Action? OnTrayIconClicked;
    public event Action? OnContextMenuRequested;
    public event Action? OnTaskbarCreated;
    public event Action? OnSystemThemeOrPowerChanged;
    public event Action? OnGracefulShutdownRequested;

    public IntPtr CurrentHIcon
    {
        get { lock (_lock) return _currentHIcon; }
    }

    public string? CurrentTooltip { get; private set; }
    public uint TaskbarCreatedMessageId => _taskbarCreatedMessage;
    public unsafe nint WindowHandle => (nint)_hwnd.Value;

    public TrayRenderer(
        ITrayIconRasterizer? rasterizer = null,
        INativeIconFactory? iconFactory = null,
        Func<bool>? isLightTaskbarProvider = null,
        bool showTrayIcon = true,
        ITelemetryDiagnosticSink? diagnosticSink = null)
    {
        _rasterizer = rasterizer ?? TrayIconRasterizer.CreateDefault();
        _iconFactory = iconFactory ?? new Win32NativeIconFactory();
        _isLightTaskbarProvider = isLightTaskbarProvider ?? WindowsThemeDetector.IsLightTaskbar;
        _showTrayIcon = showTrayIcon;
        _diagnosticSink = diagnosticSink;
        InitializeHostWindow();
    }

    private unsafe void InitializeHostWindow()
    {
        try
        {
            fixed (char* msgNamePtr = Win32UiConstants.TaskbarCreatedMessageName)
            {
                _taskbarCreatedMessage = PInvoke.RegisterWindowMessage(new PCWSTR(msgNamePtr));
            }

            HMODULE hInstance = PInvoke.GetModuleHandle((PCWSTR)null);

            fixed (char* classNamePtr = Win32UiConstants.TrayHostWindowClass)
            fixed (char* windowTitlePtr = Win32UiConstants.TrayHostWindowTitle)
            {
                var wcx = new WNDCLASSEXW
                {
                    cbSize = (uint)sizeof(WNDCLASSEXW),
                    lpfnWndProc = new WNDPROC(&StaticTrayWndProc),
                    hInstance = new HINSTANCE(hInstance.Value),
                    lpszClassName = new PCWSTR(classNamePtr)
                };

                PInvoke.RegisterClassEx(&wcx);

                t_creatingInstance = this;
                try
                {
                    _hwnd = PInvoke.CreateWindowEx(
                        0,
                        new PCWSTR(classNamePtr),
                        new PCWSTR(windowTitlePtr),
                        0,
                        0,
                        0,
                        0,
                        0,
                        default,
                        default,
                        hInstance,
                        null);
                }
                finally
                {
                    t_creatingInstance = null;
                }

                if (!_hwnd.IsNull)
                {
                    Instances[(nint)_hwnd.Value] = this;
                }
            }
        }
        catch (Exception ex) when (ex is Win32Exception or ExternalException or UnauthorizedAccessException or InvalidOperationException)
        {
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"TrayRenderer.InitializeHostWindow failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe LRESULT StaticTrayWndProc(HWND hWnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        nint key = (nint)hWnd.Value;
        if (!Instances.TryGetValue(key, out TrayRenderer? instance) && t_creatingInstance != null)
        {
            instance = t_creatingInstance;
            Instances[key] = instance;
        }

        if (instance != null && instance.HandleWindowMessage(msg, (IntPtr)wParam.Value, lParam.Value))
        {
            return default;
        }

        return PInvoke.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public bool HandleWindowMessage(uint msg, IntPtr lParam)
        => HandleWindowMessage(msg, IntPtr.Zero, lParam);

    public bool HandleWindowMessage(uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == PInvoke.WM_CLOSE)
        {
            OnGracefulShutdownRequested?.Invoke();
            return true;
        }

        if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
        {
            Recreate();
            OnTaskbarCreated?.Invoke();
            return true;
        }

        if (msg == PInvoke.WM_SETTINGCHANGE
            || msg == PInvoke.WM_THEMECHANGED
            || (msg == PInvoke.WM_POWERBROADCAST && (uint)wParam.ToInt64() == PInvoke.PBT_APMPOWERSTATUSCHANGE))
        {
            OnSystemThemeOrPowerChanged?.Invoke();
            return false;
        }

        if (msg == Win32UiConstants.WmTrayIcon)
        {
            uint evt = (uint)(lParam.ToInt64() & 0xFFFF);
            if (evt == PInvoke.WM_LBUTTONUP)
            {
                if (!_hwnd.IsNull)
                {
                    PInvoke.SetForegroundWindow(_hwnd);
                }

                OnTrayIconClicked?.Invoke();
            }
            else if (evt == PInvoke.WM_RBUTTONUP)
            {
                if (!_hwnd.IsNull)
                {
                    PInvoke.SetForegroundWindow(_hwnd);
                }

                OnContextMenuRequested?.Invoke();
            }
        }

        return false;
    }

    public unsafe void UpdateIcon(UpsOperationalState state, int batteryPct, int dpi = LayoutTokens.DefaultDpi)
    {
        bool hasUpdate;
        lock (_lock)
        {
            _lastIconState = state;
            _lastBatteryPct = batteryPct;
            _lastDpi = dpi;
            _hasRenderedOnce = true;
            hasUpdate = _hasUpdateAvailable;
        }

        int size = _rasterizer.ResolvePhysicalSize(dpi);
        uint[] pixels = _rasterizer.RenderArgbPixels(state, batteryPct, size, _isLightTaskbarProvider(), hasUpdate);
        IntPtr hNew = _iconFactory.CreateFromArgbPixels(pixels, size);

        lock (_lock)
        {
            _iconFactory.DestroyIcon(_currentHIcon);
            _currentHIcon = hNew;

            if (!_hwnd.IsNull && _currentHIcon != IntPtr.Zero)
            {
                if (_showTrayIcon && !_iconAdded)
                {
                    _nid = new NOTIFYICONDATAW
                    {
                        cbSize = (uint)sizeof(NOTIFYICONDATAW),
                        hWnd = _hwnd,
                        uID = Win32UiConstants.TrayIconId,
                        uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP,
                        uCallbackMessage = Win32UiConstants.WmTrayIcon,
                        hIcon = new HICON(_currentHIcon)
                    };
                    SetTipText(CurrentTooltip ?? ApplicationDefaults.DefaultUpsDisplayName);
                    fixed (NOTIFYICONDATAW* pNid = &_nid)
                    {
                        _iconAdded = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, pNid);
                    }
                }
                else if (_iconAdded)
                {
                    _nid.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_ICON;
                    _nid.hIcon = new HICON(_currentHIcon);
                    fixed (NOTIFYICONDATAW* pNid = &_nid)
                    {
                        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, pNid);
                    }
                }
            }
        }
    }

    public void SetUpdateAvailable(bool hasUpdate, string? version = null)
    {
        bool shouldRedraw;
        UpsOperationalState state;
        int batteryPct;
        int dpi;
        lock (_lock)
        {
            if (_isDisposed || _hasUpdateAvailable == hasUpdate)
            {
                return;
            }

            _hasUpdateAvailable = hasUpdate;
            shouldRedraw = _hasRenderedOnce;
            state = _lastIconState;
            batteryPct = _lastBatteryPct;
            dpi = _lastDpi;
        }

        if (shouldRedraw)
        {
            UpdateIcon(state, batteryPct, dpi);
        }
    }

    public unsafe void SetTooltip(string text)
    {
        lock (_lock)
        {
            CurrentTooltip = text;
            if (_iconAdded && !_hwnd.IsNull)
            {
                _nid.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
                SetTipText(text);
                fixed (NOTIFYICONDATAW* pNid = &_nid)
                {
                    PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, pNid);
                }
            }
        }
    }

    public unsafe void SetTrayIconVisibility(bool visible)
    {
        lock (_lock)
        {
            if (_showTrayIcon == visible)
            {
                return;
            }

            CancelTemporaryBalloonCleanupLocked();

            _showTrayIcon = visible;
            if (_hwnd.IsNull)
            {
                return;
            }

            if (!visible)
            {
                if (_iconAdded)
                {
                    fixed (NOTIFYICONDATAW* pNid = &_nid)
                    {
                        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, pNid);
                    }

                    _iconAdded = false;
                }
            }
            else if (_currentHIcon != IntPtr.Zero)
            {
                if (!_iconAdded)
                {
                    _nid = new NOTIFYICONDATAW
                    {
                        cbSize = (uint)sizeof(NOTIFYICONDATAW),
                        hWnd = _hwnd,
                        uID = Win32UiConstants.TrayIconId,
                        uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP,
                        uCallbackMessage = Win32UiConstants.WmTrayIcon,
                        hIcon = new HICON(_currentHIcon)
                    };
                    SetTipText(CurrentTooltip ?? ApplicationDefaults.DefaultUpsDisplayName);
                    fixed (NOTIFYICONDATAW* pNid = &_nid)
                    {
                        _iconAdded = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, pNid);
                    }
                }
                else
                {
                    _nid.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
                    _nid.uCallbackMessage = Win32UiConstants.WmTrayIcon;
                    _nid.hIcon = new HICON(_currentHIcon);
                    SetTipText(CurrentTooltip ?? ApplicationDefaults.DefaultUpsDisplayName);
                    fixed (NOTIFYICONDATAW* pNid = &_nid)
                    {
                        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, pNid);
                    }
                }
            }
        }
    }

    public unsafe void ShowBalloon(string title, string message, NotificationSeverity severity)
    {
        lock (_lock)
        {
            if (_isDisposed || _hwnd.IsNull)
            {
                return;
            }

            string safeTitle = title ?? string.Empty;
            string safeMessage = message ?? string.Empty;
            NOTIFY_ICON_INFOTIP_FLAGS infoFlags = MapBalloonInfoFlags(severity);

            if (_iconAdded)
            {
                _nid.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_INFO;
                _nid.dwInfoFlags = infoFlags;
                SetInfoTitle(safeTitle);
                SetInfoText(safeMessage);
                fixed (NOTIFYICONDATAW* pNid = &_nid)
                {
                    PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, pNid);
                }

                if (!_showTrayIcon)
                {
                    ScheduleTemporaryBalloonCleanupLocked();
                }

                return;
            }

            if (!_showTrayIcon && _currentHIcon != IntPtr.Zero)
            {
                _nid = new NOTIFYICONDATAW
                {
                    cbSize = (uint)sizeof(NOTIFYICONDATAW),
                    hWnd = _hwnd,
                    uID = Win32UiConstants.TrayIconId,
                    uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE
                        | NOTIFY_ICON_DATA_FLAGS.NIF_ICON
                        | NOTIFY_ICON_DATA_FLAGS.NIF_TIP
                        | NOTIFY_ICON_DATA_FLAGS.NIF_INFO,
                    uCallbackMessage = Win32UiConstants.WmTrayIcon,
                    hIcon = new HICON(_currentHIcon),
                    dwInfoFlags = infoFlags
                };
                SetTipText(CurrentTooltip ?? ApplicationDefaults.DefaultUpsDisplayName);
                SetInfoTitle(safeTitle);
                SetInfoText(safeMessage);

                fixed (NOTIFYICONDATAW* pNid = &_nid)
                {
                    _iconAdded = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, pNid);
                }

                if (_iconAdded)
                {
                    ScheduleTemporaryBalloonCleanupLocked();
                }
            }
        }
    }

    public unsafe void Recreate()
    {
        lock (_lock)
        {
            CancelTemporaryBalloonCleanupLocked();
            if (_iconAdded)
            {
                fixed (NOTIFYICONDATAW* pNid = &_nid)
                {
                    PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, pNid);
                }
                _iconAdded = false;
            }
            if (_showTrayIcon && _currentHIcon != IntPtr.Zero && !_hwnd.IsNull)
            {
                _nid.uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP;
                _nid.hIcon = new HICON(_currentHIcon);
                fixed (NOTIFYICONDATAW* pNid = &_nid)
                {
                    _iconAdded = PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, pNid);
                }
            }
        }
    }

    public unsafe ViewRect? TryGetIconRect()
    {
        lock (_lock)
        {
            if (!_iconAdded || _hwnd.IsNull)
            {
                return null;
            }

            var identifier = new NOTIFYICONIDENTIFIER
            {
                cbSize = (uint)sizeof(NOTIFYICONIDENTIFIER),
                hWnd = _hwnd,
                uID = Win32UiConstants.TrayIconId,
                guidItem = Guid.Empty
            };

            int hresult = PInvoke.Shell_NotifyIconGetRect(in identifier, out RECT iconRect).Value;
            if (hresult < 0 || iconRect.right <= iconRect.left || iconRect.bottom <= iconRect.top)
            {
                return null;
            }

            return new ViewRect(iconRect.left, iconRect.top, iconRect.right, iconRect.bottom);
        }
    }

    public unsafe void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            CancelTemporaryBalloonCleanupLocked();

            if (_iconAdded)
            {
                fixed (NOTIFYICONDATAW* pNid = &_nid)
                {
                    PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, pNid);
                }
                _iconAdded = false;
            }
            if (_currentHIcon != IntPtr.Zero)
            {
                _iconFactory.DestroyIcon(_currentHIcon);
                _currentHIcon = IntPtr.Zero;
            }
            if (!_hwnd.IsNull)
            {
                Instances.TryRemove((nint)_hwnd.Value, out _);
                PInvoke.DestroyWindow(_hwnd);
                _hwnd = default;
            }
        }
    }

    private void ScheduleTemporaryBalloonCleanupLocked()
    {
        long generation = ++_temporaryBalloonGeneration;
        _temporaryBalloonTimer?.Dispose();
        _temporaryBalloonTimer = new Timer(
            CleanupTemporaryBalloonIcon,
            generation,
            Win32UiConstants.TemporaryBalloonCleanupMs,
            Timeout.Infinite);
    }

    private void CancelTemporaryBalloonCleanupLocked()
    {
        _temporaryBalloonGeneration++;
        _temporaryBalloonTimer?.Dispose();
        _temporaryBalloonTimer = null;
    }

    private unsafe void CleanupTemporaryBalloonIcon(object? state)
    {
        long callbackGeneration = state is long g ? g : -1;
        lock (_lock)
        {
            if (_isDisposed
                || callbackGeneration != _temporaryBalloonGeneration
                || _showTrayIcon
                || !_iconAdded
                || _hwnd.IsNull)
            {
                return;
            }

            fixed (NOTIFYICONDATAW* pNid = &_nid)
            {
                PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, pNid);
            }

            _iconAdded = false;
            _temporaryBalloonTimer?.Dispose();
            _temporaryBalloonTimer = null;
        }
    }

    private static NOTIFY_ICON_INFOTIP_FLAGS MapBalloonInfoFlags(NotificationSeverity severity) => severity switch
    {
        NotificationSeverity.Warning => NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING,
        NotificationSeverity.Critical => NOTIFY_ICON_INFOTIP_FLAGS.NIIF_ERROR,
        _ => NOTIFY_ICON_INFOTIP_FLAGS.NIIF_INFO
    };

    private unsafe void SetTipText(string? text)
    {
        fixed (char* tipPtr = _nid.szTip.AsSpan())
        {
            CopyTruncatedText(tipPtr, _nid.szTip.Length - 1, text);
        }
    }

    private unsafe void SetInfoTitle(string? text)
    {
        fixed (char* titlePtr = _nid.szInfoTitle.AsSpan())
        {
            int maxChars = Math.Min(_nid.szInfoTitle.Length - 1, Win32UiConstants.BalloonTitleMaxLength);
            CopyTruncatedText(titlePtr, maxChars, text);
        }
    }

    private unsafe void SetInfoText(string? text)
    {
        fixed (char* infoPtr = _nid.szInfo.AsSpan())
        {
            int maxChars = Math.Min(_nid.szInfo.Length - 1, Win32UiConstants.BalloonMessageMaxLength);
            CopyTruncatedText(infoPtr, maxChars, text);
        }
    }

    private static unsafe void CopyTruncatedText(char* destination, int maxChars, string? text)
    {
        string value = text ?? string.Empty;
        int copyLen = Math.Min(value.Length, maxChars);
        if (copyLen > 0 && char.IsHighSurrogate(value[copyLen - 1]))
        {
            copyLen--;
        }

        for (int i = 0; i < copyLen; i++)
        {
            destination[i] = value[i];
        }

        destination[copyLen] = '\0';
    }
}
