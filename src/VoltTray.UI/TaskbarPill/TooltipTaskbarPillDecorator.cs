using VoltTray.Core.Telemetry;
using VoltTray.UI.Models;

namespace VoltTray.UI.TaskbarPill;

/// <summary>
/// Decorator over ITaskbarPillView that coordinates hover tooltips via ITaskbarTooltipProvider
/// without coupling TaskbarPillWindow to Win32 tooltip interop.
/// </summary>
internal sealed class TooltipTaskbarPillDecorator : ITaskbarPillView
{
    private readonly ITaskbarPillView _inner;
    private readonly ITaskbarTooltipProvider _tooltipProvider;
    private readonly ITaskbarPillHostEvents? _hostEvents;
    private string? _availableUpdateVersion;
    private UpsTelemetry? _lastTelemetry;
    private bool _isDisposed;

    public event Action? OnPillLeftClicked;
    public event Action? OnPillRightClicked;

    public bool IsVisible => _inner.IsVisible;
    public int CurrentDpi => _inner.CurrentDpi;
    public ViewRect CurrentBounds => _inner.CurrentBounds;

    public TooltipTaskbarPillDecorator(ITaskbarPillView inner, ITaskbarTooltipProvider tooltipProvider)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _tooltipProvider = tooltipProvider ?? throw new ArgumentNullException(nameof(tooltipProvider));

        _inner.OnPillLeftClicked += HandleInnerLeftClicked;
        _inner.OnPillRightClicked += HandleInnerRightClicked;

        _hostEvents = inner as ITaskbarPillHostEvents;
        if (_hostEvents != null)
        {
            if (_hostEvents.WindowHandle != IntPtr.Zero)
            {
                _tooltipProvider.Attach(_hostEvents.WindowHandle);
            }

            _hostEvents.OnNativeWindowRecreated += HandleNativeWindowRecreated;
            _hostEvents.OnHoverEntered += HandleHoverEntered;
            _hostEvents.OnHoverExited += HandleHoverExited;
            _hostEvents.OnZOrderRestored += HandleZOrderRestored;
        }
    }

    public void Update(UpsTelemetry telemetry)
    {
        ArgumentNullException.ThrowIfNull(telemetry);
        _lastTelemetry = telemetry;
        _tooltipProvider.Update(TooltipMessage.FromTelemetry(telemetry, TrayIconMode.Large, _availableUpdateVersion));
        _inner.Update(telemetry);
    }

    public void SetUpdateAvailable(bool hasUpdate, string? version = null)
    {
        _availableUpdateVersion = hasUpdate ? version : null;
        if (_lastTelemetry is not null)
        {
            _tooltipProvider.Update(TooltipMessage.FromTelemetry(_lastTelemetry, TrayIconMode.Large, _availableUpdateVersion));
        }

        _inner.SetUpdateAvailable(hasUpdate, version);
    }

    public void Hide()
    {
        _tooltipProvider.Hide();
        _inner.Hide();
    }

    public void HandleTaskbarCreated()
    {
        _tooltipProvider.Hide();
        _inner.HandleTaskbarCreated();
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _inner.OnPillLeftClicked -= HandleInnerLeftClicked;
        _inner.OnPillRightClicked -= HandleInnerRightClicked;

        if (_hostEvents != null)
        {
            _hostEvents.OnNativeWindowRecreated -= HandleNativeWindowRecreated;
            _hostEvents.OnHoverEntered -= HandleHoverEntered;
            _hostEvents.OnHoverExited -= HandleHoverExited;
            _hostEvents.OnZOrderRestored -= HandleZOrderRestored;
        }

        _tooltipProvider.Dispose();
        _inner.Dispose();
    }

    private void HandleInnerLeftClicked()
    {
        _tooltipProvider.Hide();
        OnPillLeftClicked?.Invoke();
    }

    private void HandleInnerRightClicked()
    {
        _tooltipProvider.Hide();
        OnPillRightClicked?.Invoke();
    }

    private void HandleNativeWindowRecreated(nint hwnd) => _tooltipProvider.Attach(hwnd);
    private void HandleHoverEntered(ViewRect bounds) => _tooltipProvider.ShowAt(bounds);
    private void HandleHoverExited() => _tooltipProvider.Hide();
    private void HandleZOrderRestored() => _tooltipProvider.EnsureTopmost();
}
