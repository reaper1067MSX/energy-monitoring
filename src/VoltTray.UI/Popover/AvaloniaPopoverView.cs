using System.Globalization;
using Avalonia;
using Avalonia.Platform;
using Avalonia.Threading;
using VoltTray.Core.History;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Hosting;
using VoltTray.UI.Models;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Primitives;

namespace VoltTray.UI.Popover;

internal sealed class AvaloniaPopoverView : IPopoverView
{
    private readonly IThemeResourceCoordinator _resourceCoordinator;
    private readonly ITransparencyStatusProvider _transparencyProvider;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<long> _tickClock;
    private readonly Func<CultureInfo> _cultureProvider;
    private readonly bool _enableWindow;

    private PopoverWindow? _window;
    private AvaloniaPopoverViewModel? _viewModel;
    private DateTimeOffset? _lastHiddenAt;
    private long _lastShownTickMs;
    private bool _isVisible;
    private bool _isClosing;
    private bool _disposed;
    private UITheme _currentTheme = UITheme.Dark;

    public AvaloniaPopoverView(
        IThemeResourceCoordinator resourceCoordinator,
        ITransparencyStatusProvider transparencyProvider,
        Func<DateTimeOffset>? clock = null,
        Func<long>? tickClock = null,
        Func<CultureInfo>? cultureProvider = null,
        bool enableWindow = true)
    {
        _resourceCoordinator = resourceCoordinator ?? throw new ArgumentNullException(nameof(resourceCoordinator));
        _transparencyProvider = transparencyProvider ?? throw new ArgumentNullException(nameof(transparencyProvider));
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _tickClock = tickClock ?? (() => Environment.TickCount64);
        _cultureProvider = cultureProvider ?? (() => UiLocalizationCatalog.ResolvePreferredCulture());
        _enableWindow = enableWindow;
    }

    public bool IsVisible => _isVisible;
    public UITheme CurrentTheme => _currentTheme;
    internal bool HasActiveWindow => _window != null;
    internal PopoverWindow? CurrentWindow => _window;
    internal AvaloniaPopoverViewModel? CurrentViewModel => _viewModel;

    public event Action? OnSelfTestRequested;
    public event Action? OnToggleBeeperRequested;
    public event Action? OnResumeMonitoringRequested;
    public event Action? OnSettingsRequested;
    public event Action? OnThemeToggleRequested;
    public event Action? OnRetryUsbScanRequested;

    public void Show(UpsTelemetry telemetry, UITheme theme, ViewRect iconRect, TaskbarEdge edge, ViewRect workArea)
        => Show(telemetry, theme, iconRect, edge, workArea, history: null, isDryRun: false, pausedMinutesRemaining: null, criticalShutdownPercentThreshold: null);

    public void Show(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect iconRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history)
        => Show(telemetry, theme, iconRect, edge, workArea, history, isDryRun: false, pausedMinutesRemaining: null, criticalShutdownPercentThreshold: null);

    public void Show(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect iconRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history,
        bool isDryRun,
        int? pausedMinutesRemaining = null)
        => Show(telemetry, theme, iconRect, edge, workArea, history, isDryRun, pausedMinutesRemaining, criticalShutdownPercentThreshold: null);

    public void Show(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect iconRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history,
        bool isDryRun,
        int? pausedMinutesRemaining,
        int? criticalShutdownPercentThreshold)
    {
        ArgumentNullException.ThrowIfNull(telemetry);
        if (_disposed)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            ShowCore(telemetry, theme, iconRect, edge, workArea, history, isDryRun, pausedMinutesRemaining, criticalShutdownPercentThreshold);
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed)
                {
                    ShowCore(telemetry, theme, iconRect, edge, workArea, history, isDryRun, pausedMinutesRemaining, criticalShutdownPercentThreshold);
                }
            });
        }
    }

    public void Hide()
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            HideCore();
        }
        else if (_window != null || _isVisible)
        {
            Dispatcher.UIThread.Post(HideCore);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Dispatcher.UIThread.CheckAccess())
        {
            HideCore();
        }
        else if (_window != null || _isVisible)
        {
            Dispatcher.UIThread.Post(HideCore);
        }
        else
        {
            _isVisible = false;
        }
    }

    internal void HandleDeactivated()
    {
        if (_isClosing || !_isVisible)
        {
            return;
        }

        if (_tickClock() - _lastShownTickMs < PopoverLayoutConstants.ShowGracePeriodMs)
        {
            return;
        }

        HideCore();
    }

    private void ShowCore(
        UpsTelemetry telemetry,
        UITheme theme,
        ViewRect iconRect,
        TaskbarEdge edge,
        ViewRect workArea,
        TelemetryHistorySnapshot? history,
        bool isDryRun,
        int? pausedMinutesRemaining,
        int? criticalShutdownPercentThreshold)
    {
        if (_disposed)
        {
            return;
        }

        if (!_isVisible && IsToggleDebounced())
        {
            return;
        }

        bool wasVisible = _isVisible;
        _currentTheme = theme;

        if (Application.Current is Application app)
        {
            _resourceCoordinator.EnsureLoaded(app, theme);
        }

        CultureInfo culture = _cultureProvider();

        if (_viewModel == null)
        {
            _viewModel = new AvaloniaPopoverViewModel(_clock);
            _viewModel.SelfTestRequested += HandleSelfTestRequested;
            _viewModel.ToggleBeeperRequested += HandleToggleBeeperRequested;
            _viewModel.ResumeMonitoringRequested += HandleResumeMonitoringRequested;
            _viewModel.SettingsRequested += HandleSettingsRequested;
            _viewModel.ThemeToggleRequested += HandleThemeToggleRequested;
            _viewModel.RetryUsbScanRequested += HandleRetryUsbScanRequested;
        }

        _viewModel.Update(telemetry, theme, history, isDryRun, pausedMinutesRemaining, culture, criticalShutdownPercentThreshold);
        _isVisible = true;

        if (_enableWindow)
        {
            if (_window == null)
            {
                _window = new PopoverWindow(_transparencyProvider, HideCore);
                _window.Deactivated += OnWindowDeactivated;
                _window.Closed += OnWindowClosed;
                _window.AttachViewModel(_viewModel);

                double scaling = ResolveScaling(_window, iconRect);
                _window.Measure(new Size(LayoutTokens.PopoverWidth, double.PositiveInfinity));
                double measuredHeight = _window.DesiredSize.Height > PopoverLayoutConstants.MinClientHeightThreshold
                    ? _window.DesiredSize.Height
                    : LayoutTokens.PopoverCardHeight;

                ViewRect initialBounds = PopoverPlacementCalculator.CalculateScaled(
                    iconRect,
                    edge,
                    workArea,
                    LayoutTokens.PopoverWidth,
                    measuredHeight,
                    scaling);
                _window.Position = new PixelPoint(initialBounds.Left, initialBounds.Top);
                _window.Show();

                double finalHeight = _window.ClientSize.Height > PopoverLayoutConstants.MinClientHeightThreshold
                    ? _window.ClientSize.Height
                    : measuredHeight;
                ViewRect finalBounds = PopoverPlacementCalculator.CalculateScaled(
                    iconRect,
                    edge,
                    workArea,
                    LayoutTokens.PopoverWidth,
                    finalHeight,
                    scaling);
                if (finalBounds != initialBounds)
                {
                    _window.Position = new PixelPoint(finalBounds.Left, finalBounds.Top);
                }

                _window.Activate();
            }
            else
            {
                _window.UpdateSurfaceTransparency();
                double scaling = ResolveScaling(_window, iconRect);
                double heightDips = _window.ClientSize.Height > PopoverLayoutConstants.MinClientHeightThreshold
                    ? _window.ClientSize.Height
                    : LayoutTokens.PopoverCardHeight;
                ViewRect bounds = PopoverPlacementCalculator.CalculateScaled(
                    iconRect,
                    edge,
                    workArea,
                    LayoutTokens.PopoverWidth,
                    heightDips,
                    scaling);
                _window.Position = new PixelPoint(bounds.Left, bounds.Top);
            }
        }

        if (!wasVisible)
        {
            _lastShownTickMs = _tickClock();
        }
    }

    private void HideCore()
    {
        if (_isClosing || (!_isVisible && _window == null && _viewModel == null))
        {
            return;
        }

        _isClosing = true;
        try
        {
            if (_isVisible)
            {
                _lastHiddenAt = _clock();
            }

            _isVisible = false;

            if (_window is PopoverWindow window)
            {
                _window = null;
                window.Deactivated -= OnWindowDeactivated;
                window.Closed -= OnWindowClosed;
                window.CloseAndDetach();
            }

            DetachViewModel();
        }
        finally
        {
            _isClosing = false;
        }
    }

    private bool IsToggleDebounced()
    {
        if (!_lastHiddenAt.HasValue)
        {
            return false;
        }

        return (_clock() - _lastHiddenAt.Value).TotalMilliseconds < LayoutTokens.PopoverDebounceMs;
    }

    private static double ResolveScaling(PopoverWindow window, ViewRect iconRect)
    {
        Screen? screen = window.Screens.ScreenFromPoint(new PixelPoint(iconRect.Left, iconRect.Top))
            ?? window.Screens.Primary;
        return screen?.Scaling ?? PopoverLayoutConstants.ScalingDefault;
    }

    private void OnWindowDeactivated(object? sender, EventArgs e) => HandleDeactivated();

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        if (_isVisible)
        {
            _lastHiddenAt = _clock();
        }

        _isVisible = false;
        if (_window is PopoverWindow window)
        {
            window.Deactivated -= OnWindowDeactivated;
            window.Closed -= OnWindowClosed;
            _window = null;
        }

        DetachViewModel();
    }

    private void DetachViewModel()
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.SelfTestRequested -= HandleSelfTestRequested;
        _viewModel.ToggleBeeperRequested -= HandleToggleBeeperRequested;
        _viewModel.ResumeMonitoringRequested -= HandleResumeMonitoringRequested;
        _viewModel.SettingsRequested -= HandleSettingsRequested;
        _viewModel.ThemeToggleRequested -= HandleThemeToggleRequested;
        _viewModel.RetryUsbScanRequested -= HandleRetryUsbScanRequested;
        _viewModel.ClearCollections();
        _viewModel = null;
    }

    private void HandleSelfTestRequested() => OnSelfTestRequested?.Invoke();

    private void HandleToggleBeeperRequested() => OnToggleBeeperRequested?.Invoke();

    private void HandleResumeMonitoringRequested() => OnResumeMonitoringRequested?.Invoke();

    private void HandleSettingsRequested() => OnSettingsRequested?.Invoke();

    private void HandleThemeToggleRequested() => OnThemeToggleRequested?.Invoke();

    private void HandleRetryUsbScanRequested() => OnRetryUsbScanRequested?.Invoke();
}
