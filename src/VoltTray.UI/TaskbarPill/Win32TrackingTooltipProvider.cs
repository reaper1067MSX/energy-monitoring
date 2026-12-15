using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.WindowsAndMessaging;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Interop;
using VoltTray.UI.Models;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Win32 tooltips_class32 adapter using explicit tracking mode (TTF_TRACK | TTF_ABSOLUTE)
/// so WS_EX_LAYERED | WS_EX_NOACTIVATE taskbar pills display tooltips reliably on Windows 11.
/// </summary>
internal sealed class Win32TrackingTooltipProvider : ITaskbarTooltipProvider
{
    private readonly object _lock = new();
    private HWND _ownerHwnd;
    private HWND _tooltipHwnd;
    private string? _lastFormattedText;
    private bool _isDisposed;

    public TooltipMessage? CurrentMessage { get; private set; }
    public bool IsRegistered { get; private set; }
    public bool IsVisible => !_tooltipHwnd.IsNull && PInvoke.IsWindowVisible(_tooltipHwnd);

    public unsafe void Attach(nint ownerWindowHandle)
    {
        if (ownerWindowHandle == IntPtr.Zero)
        {
            return;
        }

        HWND oldTooltip = default;
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            if ((nint)_ownerHwnd.Value == ownerWindowHandle && !_tooltipHwnd.IsNull && PInvoke.IsWindow(_tooltipHwnd))
            {
                return;
            }

            oldTooltip = _tooltipHwnd;
            _tooltipHwnd = default;
            _ownerHwnd = new HWND((void*)ownerWindowHandle);
            IsRegistered = false;
        }

        if (!oldTooltip.IsNull)
        {
            PInvoke.DestroyWindow(oldTooltip);
        }

        try
        {
            HMODULE hInstance = PInvoke.GetModuleHandle((PCWSTR)null);
            HWND created;
            fixed (char* tooltipClassPtr = Win32UiConstants.TooltipsClassName)
            {
                created = PInvoke.CreateWindowEx(
                    WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TRANSPARENT | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                    new PCWSTR(tooltipClassPtr),
                    default,
                    WINDOW_STYLE.WS_POPUP | (WINDOW_STYLE)(Win32UiConstants.TtsAlwaysTip | Win32UiConstants.TtsNoPrefix),
                    0,
                    0,
                    0,
                    0,
                    _ownerHwnd,
                    default,
                    hInstance,
                    null);
            }

            if (created.IsNull)
            {
                return;
            }

            PInvoke.SendMessage(created, Win32UiConstants.TtmSetMaxTipWidth, default, new LPARAM(Win32UiConstants.TooltipMaxWidthPx));
            PInvoke.SendMessage(created, Win32UiConstants.TtmSetDelayTime, new WPARAM(Win32UiConstants.TtdtInitial), new LPARAM(Win32UiConstants.TooltipInitialDelayMs));

            bool registered;
            fixed (char* initialTextPtr = _lastFormattedText ?? string.Empty)
            {
                var toolInfo = new TTTOOLINFOW
                {
                    cbSize = GetToolInfoV2Size(),
                    uFlags = (TOOLTIP_FLAGS)(Win32UiConstants.TtfIdIsHwnd | Win32UiConstants.TtfTrack | Win32UiConstants.TtfAbsolute),
                    hwnd = _ownerHwnd,
                    uId = (nuint)_ownerHwnd.Value,
                    lpszText = new PWSTR(initialTextPtr)
                };

                LRESULT added = PInvoke.SendMessage(created, Win32UiConstants.TtmAddToolW, default, new LPARAM((nint)(&toolInfo)));
                registered = added.Value != 0;
            }

            lock (_lock)
            {
                if (_isDisposed)
                {
                    PInvoke.DestroyWindow(created);
                    return;
                }

                _tooltipHwnd = created;
                IsRegistered = registered;
            }

            if (registered)
            {
                PInvoke.SendMessage(created, Win32UiConstants.TtmActivate, new WPARAM(1), default);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException)
        {
            // Headless / non-interactive environment fallback.
        }
    }

    public unsafe void Update(TooltipMessage message)
    {
        string formatted = message.Format();
        HWND tooltip;
        HWND owner;

        lock (_lock)
        {
            if (_isDisposed || string.Equals(_lastFormattedText, formatted, StringComparison.Ordinal))
            {
                return;
            }

            CurrentMessage = message;
            _lastFormattedText = formatted;
            tooltip = _tooltipHwnd;
            owner = _ownerHwnd;
        }

        if (tooltip.IsNull || owner.IsNull)
        {
            return;
        }

        fixed (char* textPtr = formatted)
        {
            var toolInfo = new TTTOOLINFOW
            {
                cbSize = GetToolInfoV2Size(),
                uFlags = (TOOLTIP_FLAGS)Win32UiConstants.TtfIdIsHwnd,
                hwnd = owner,
                uId = (nuint)owner.Value,
                lpszText = new PWSTR(textPtr)
            };

            PInvoke.SendMessage(tooltip, Win32UiConstants.TtmUpdateTipTextW, default, new LPARAM((nint)(&toolInfo)));
        }
    }

    public unsafe void ShowAt(ViewRect anchorBounds)
    {
        HWND tooltip;
        HWND owner;
        string? text;
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            tooltip = _tooltipHwnd;
            owner = _ownerHwnd;
            text = _lastFormattedText;
        }

        if (tooltip.IsNull || owner.IsNull || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        int x = Math.Max(Win32UiConstants.TooltipScreenEdgeMarginPx, anchorBounds.Left);
        int y = Math.Max(Win32UiConstants.TooltipScreenEdgeMarginPx, anchorBounds.Top - Win32UiConstants.TooltipAbovePillOffsetPx);
        nint packedPoint = ((nint)y << 16) | (nint)(x & 0xFFFF);
        PInvoke.SendMessage(tooltip, Win32UiConstants.TtmTrackPosition, default, new LPARAM(packedPoint));

        var toolInfo = new TTTOOLINFOW
        {
            cbSize = GetToolInfoV2Size(),
            uFlags = (TOOLTIP_FLAGS)Win32UiConstants.TtfIdIsHwnd,
            hwnd = owner,
            uId = (nuint)owner.Value
        };
        PInvoke.SendMessage(tooltip, Win32UiConstants.TtmTrackActivate, new WPARAM(1), new LPARAM((nint)(&toolInfo)));
        EnsureTopmost();
    }

    public unsafe void Hide()
    {
        HWND tooltip;
        HWND owner;
        lock (_lock)
        {
            tooltip = _tooltipHwnd;
            owner = _ownerHwnd;
        }

        if (tooltip.IsNull || owner.IsNull)
        {
            return;
        }

        var toolInfo = new TTTOOLINFOW
        {
            cbSize = GetToolInfoV2Size(),
            uFlags = (TOOLTIP_FLAGS)Win32UiConstants.TtfIdIsHwnd,
            hwnd = owner,
            uId = (nuint)owner.Value
        };
        PInvoke.SendMessage(tooltip, Win32UiConstants.TtmTrackActivate, default, new LPARAM((nint)(&toolInfo)));
    }

    public unsafe void EnsureTopmost()
    {
        HWND tooltip;
        lock (_lock)
        {
            tooltip = _tooltipHwnd;
        }

        if (tooltip.IsNull)
        {
            return;
        }

        PInvoke.SetWindowPos(
            tooltip,
            new HWND((void*)-1),
            0,
            0,
            0,
            0,
            SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
    }

    public void Dispose()
    {
        HWND tooltipToDestroy;
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            IsRegistered = false;
            tooltipToDestroy = _tooltipHwnd;
            _tooltipHwnd = default;
            _ownerHwnd = default;
        }

        if (!tooltipToDestroy.IsNull)
        {
            PInvoke.DestroyWindow(tooltipToDestroy);
        }
    }

    // TTTOOLINFOW_V2_SIZE excludes the v6-only lpReserved pointer so both ComCtl32 v6 and v5.82 hosts accept it on the first call.
    private static unsafe uint GetToolInfoV2Size() => (uint)(sizeof(TTTOOLINFOW) - sizeof(nint));
}
