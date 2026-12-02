using System.Runtime.InteropServices;

namespace VoltTray.Poc.MewUI.Tray;

internal sealed unsafe partial class Win32TrayHost : IDisposable
{
    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint WmAppTray = 0x8001;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmRButtonUp = 0x0205;
    private const int IdiApplication = 32512;

    private readonly nint _hwnd;
    private readonly nint _hIcon;
    private readonly Action _onLeftClick;
    private readonly Action _onRightClick;
    private bool _added;
    private bool _disposed;

    public Win32TrayHost(Action onLeftClick, Action onRightClick)
    {
        _onLeftClick = onLeftClick ?? throw new ArgumentNullException(nameof(onLeftClick));
        _onRightClick = onRightClick ?? throw new ArgumentNullException(nameof(onRightClick));
        _hIcon = LoadIconW(0, IdiApplication);
        _hwnd = CreateMessageWindow();
    }

    public void Show(string tooltip)
    {
        if (_disposed || _hwnd == 0)
        {
            return;
        }

        Update(tooltip);
    }

    public void Update(string tooltip)
    {
        if (_disposed || _hwnd == 0)
        {
            return;
        }

        var data = new NotifyIconDataW
        {
            cbSize = (uint)sizeof(NotifyIconDataW),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmAppTray,
            hIcon = _hIcon
        };

        ReadOnlySpan<char> tipSpan = tooltip.AsSpan(0, Math.Min(tooltip.Length, 127));
        tipSpan.CopyTo(new Span<char>(data.szTip, 128));
        data.szTip[tipSpan.Length] = '\0';

        Shell_NotifyIconW(_added ? NimModify : NimAdd, &data);
        _added = true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_added && _hwnd != 0)
        {
            var data = new NotifyIconDataW
            {
                cbSize = (uint)sizeof(NotifyIconDataW),
                hWnd = _hwnd,
                uID = 1
            };
            Shell_NotifyIconW(NimDelete, &data);
            _added = false;
        }

        if (_hwnd != 0)
        {
            DestroyWindow(_hwnd);
        }
    }

    private nint CreateMessageWindow()
    {
        fixed (char* className = "STATIC")
        fixed (char* title = "VoltTrayMewUiTraySink")
        {
            return CreateWindowExW(0, className, title, 0, 0, 0, 0, 0, -3, 0, 0, 0);
        }
    }

    internal void HandleCallback(uint lParam)
    {
        if (lParam == WmLButtonUp)
        {
            _onLeftClick();
        }
        else if (lParam == WmRButtonUp)
        {
            _onRightClick();
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconDataW
    {
        public uint cbSize;
        public nint hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public nint hIcon;
        public fixed char szTip[128];
        public uint dwState;
        public uint dwStateMask;
        public fixed char szInfo[256];
        public uint uTimeoutOrVersion;
        public fixed char szInfoTitle[64];
        public uint dwInfoFlags;
        public Guid guidItem;
        public nint hBalloonIcon;
    }

    [LibraryImport("shell32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Shell_NotifyIconW(uint dwMessage, NotifyIconDataW* lpData);

    [LibraryImport("user32.dll")]
    private static partial nint LoadIconW(nint hInstance, nint lpIconName);

    [LibraryImport("user32.dll")]
    private static partial nint CreateWindowExW(
        uint dwExStyle,
        char* lpClassName,
        char* lpWindowName,
        uint dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        nint hWndParent,
        nint hMenu,
        nint hInstance,
        nint lpParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint hWnd);
}
