using Avalonia;
using Avalonia.Threading;
using VoltTray.UI.Models;
using VoltTray.UI.Themes;

namespace VoltTray.UI.Settings;

internal sealed class AvaloniaSettingsView : ISettingsView
{
    private readonly IThemeResourceCoordinator _resourceCoordinator;
    private readonly IShellLinkLauncher _shellLinkLauncher;
    private readonly bool _enableNativeWindow;

    private SettingsWindow? _window;
    private SettingsViewModel? _viewModel;
    private bool _disposed;

    public AvaloniaSettingsView(
        IThemeResourceCoordinator resourceCoordinator,
        IShellLinkLauncher? shellLinkLauncher = null,
        bool enableNativeWindow = false)
    {
        _resourceCoordinator = resourceCoordinator ?? throw new ArgumentNullException(nameof(resourceCoordinator));
        _shellLinkLauncher = shellLinkLauncher ?? new Win32ShellLinkLauncher();
        _enableNativeWindow = enableNativeWindow;
    }

    public bool IsOpen => _window is not null;

    internal bool HasActiveWindow => _window is not null;
    internal SettingsWindow? CurrentWindow => _window;
    internal SettingsViewModel? CurrentViewModel => _viewModel;

    public void Show(SettingsRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_disposed || !_enableNativeWindow)
        {
            return;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            ShowCore(context);
        }
        else
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed)
                {
                    ShowCore(context);
                }
            });
        }
    }

    public void Close()
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            CloseCore();
        }
        else if (_window is not null)
        {
            Dispatcher.UIThread.Post(CloseCore);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Close();
    }

    internal SettingsWindow CreateWindow(SettingsRequestContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Application.Current is Application app)
        {
            _resourceCoordinator.EnsureLoaded(app, context.ActiveTheme);
        }

        var viewModel = new SettingsViewModel(context, _shellLinkLauncher);
        var window = new SettingsWindow();
        window.AttachViewModel(viewModel);
        _viewModel = viewModel;
        return window;
    }

    private void ShowCore(SettingsRequestContext context)
    {
        if (_window is not null)
        {
            if (Application.Current is Application app)
            {
                _resourceCoordinator.ApplyTheme(app, context.ActiveTheme);
            }

            _window.Activate();
            return;
        }

        SettingsWindow window = CreateWindow(context);
        window.Closed += HandleWindowClosed;
        _window = window;

        window.Show();
        window.Activate();
    }

    private void CloseCore()
    {
        SettingsWindow? window = _window;
        if (window is null)
        {
            _viewModel = null;
            return;
        }

        window.Closed -= HandleWindowClosed;
        _window = null;
        _viewModel?.Dispose();
        _viewModel = null;
        window.Close();
    }

    private void HandleWindowClosed(object? sender, EventArgs e)
    {
        if (sender is SettingsWindow window)
        {
            window.Closed -= HandleWindowClosed;
        }

        _window = null;
        _viewModel?.Dispose();
        _viewModel = null;
    }
}
