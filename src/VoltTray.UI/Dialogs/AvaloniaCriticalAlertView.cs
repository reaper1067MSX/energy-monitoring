using System.Globalization;
using Avalonia;
using Avalonia.Threading;
using VoltTray.UI.Themes;
using VoltTray.UI.Tokens;

namespace VoltTray.UI.Dialogs;

internal sealed class AvaloniaCriticalAlertView : ICriticalAlertView
{
    private readonly IThemeResourceCoordinator _resourceCoordinator;
    private readonly Func<CultureInfo> _cultureProvider;
    private readonly bool _enableNativeWindow;

    private CriticalShutdownAlertWindow? _window;
    private CriticalAlertViewModel? _viewModel;
    private bool _disposed;
    private bool _isVisible;

    public AvaloniaCriticalAlertView(
        IThemeResourceCoordinator resourceCoordinator,
        Func<CultureInfo>? cultureProvider = null,
        bool enableNativeWindow = false)
    {
        _resourceCoordinator = resourceCoordinator ?? throw new ArgumentNullException(nameof(resourceCoordinator));
        _cultureProvider = cultureProvider ?? (() => UiLocalizationCatalog.ResolvePreferredCulture());
        _enableNativeWindow = enableNativeWindow;
    }

    public bool IsVisible => _isVisible;
    internal CriticalShutdownAlertWindow? CurrentWindow => _window;
    internal CriticalAlertViewModel? CurrentViewModel => _viewModel;

    public event Action? OnPostponeRequested;
    public event Action? OnShutdownNowRequested;

    public void UpdateWarning(CriticalAlertContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_disposed)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            UpdateWarningCore(context);
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed)
                {
                    UpdateWarningCore(context);
                }
            });
        }
    }

    public void Dismiss()
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            DismissCore();
        }
        else if (_window != null || _isVisible)
        {
            Dispatcher.UIThread.Post(DismissCore);
        }
        else
        {
            _isVisible = false;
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
            DismissCore();
        }
        else if (_window != null || _isVisible)
        {
            Dispatcher.UIThread.Post(DismissCore);
        }
        else
        {
            _isVisible = false;
        }
    }

    internal CriticalShutdownAlertWindow CreateWindow(CriticalAlertContext context)
    {
        if (Application.Current is Application app)
        {
            _resourceCoordinator.EnsureLoaded(app, context.Theme);
        }

        var vm = new CriticalAlertViewModel();
        vm.Update(context, _cultureProvider());
        var window = new CriticalShutdownAlertWindow();
        window.AttachViewModel(vm);
        return window;
    }

    private void UpdateWarningCore(CriticalAlertContext context)
    {
        if (_disposed)
        {
            return;
        }

        if (Application.Current is Application app)
        {
            _resourceCoordinator.EnsureLoaded(app, context.Theme);
        }

        if (_viewModel == null)
        {
            _viewModel = new CriticalAlertViewModel();
            _viewModel.PostponeRequested += HandlePostponeRequested;
            _viewModel.ShutdownNowRequested += HandleShutdownNowRequested;
        }

        _viewModel.Update(context, _cultureProvider());
        _isVisible = true;

        if (_enableNativeWindow && _window == null)
        {
            _window = new CriticalShutdownAlertWindow();
            _window.AttachViewModel(_viewModel);
            _window.Closed += OnWindowClosed;
            _window.Show();
            _window.Activate();
        }
    }

    private void DismissCore()
    {
        _isVisible = false;
        if (_window is CriticalShutdownAlertWindow window)
        {
            _window = null;
            window.Closed -= OnWindowClosed;
            window.Close();
        }

        DetachViewModel();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _isVisible = false;
        if (_window is CriticalShutdownAlertWindow window)
        {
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

        _viewModel.PostponeRequested -= HandlePostponeRequested;
        _viewModel.ShutdownNowRequested -= HandleShutdownNowRequested;
        _viewModel = null;
    }

    private void HandlePostponeRequested()
    {
        OnPostponeRequested?.Invoke();
        DismissCore();
    }

    private void HandleShutdownNowRequested()
    {
        OnShutdownNowRequested?.Invoke();
        DismissCore();
    }
}
