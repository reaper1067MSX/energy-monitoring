using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using VoltTray.Poc.Avalonia.Benchmark;
using VoltTray.Poc.Avalonia.Tray;
using VoltTray.Poc.Avalonia.ViewModels;
using VoltTray.Poc.Avalonia.Views;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Tokens;

namespace VoltTray.Poc.Avalonia;

public sealed class App : Application
{
    private readonly BenchmarkRunnerOptions _options;
    private TrayIcon? _trayIcon;
    private TrayIconRenderer? _iconRenderer;
    private PopoverWindow? _popoverWindow;
    private DispatcherTimer? _pollTimer;
    private bool _disposed;

    public App()
        : this(BenchmarkRunnerOptions.Default)
    {
    }

    public App(BenchmarkRunnerOptions options)
    {
        _options = options ?? BenchmarkRunnerOptions.Default;
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            PocThemeMode initialTheme = ThemePreferenceReader.GetAppTheme();
            ApplyThemeVariant(initialTheme);

            SimulatedTelemetryProvider provider = SimulatedTelemetryProvider.Create(_options.DemoDate);
            _iconRenderer = new TrayIconRenderer();

            var openItem = new NativeMenuItem("Open VoltTray");
            var testItem = new NativeMenuItem(PocCopyTokens.BatteryTestLabel);
            var muteItem = new NativeMenuItem(PocCopyTokens.MuteAlarmLabel);
            var themeItem = new NativeMenuItem("Toggle theme");
            var exitItem = new NativeMenuItem("Exit");

            var menu = new NativeMenu();
            menu.Items.Add(openItem);
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(testItem);
            menu.Items.Add(muteItem);
            menu.Items.Add(themeItem);
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new TrayIcon
            {
                IsVisible = true,
                Menu = menu
            };
            TrayIcon.SetIcons(this, [_trayIcon]);

            desktop.ShutdownRequested += (_, _) => CleanupTrayAndTimers();
            desktop.Exit += (_, _) => CleanupTrayAndTimers();

            if (_options.Mode == PocRunMode.Standby)
            {
                _ = AvaloniaBenchmarkRunner.RunStandbyAsync(
                    _options,
                    provider,
                    _trayIcon,
                    _iconRenderer,
                    muteItem,
                    () =>
                    {
                        CleanupTrayAndTimers();
                        desktop.Shutdown(0);
                    });
            }
            else if (_options.Mode == PocRunMode.BenchmarkCycles)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    _ = AvaloniaBenchmarkRunner.RunBenchmarkCyclesAsync(
                        _options,
                        provider,
                        _trayIcon,
                        _iconRenderer,
                        muteItem,
                        this,
                        ApplyThemeVariant,
                        code =>
                        {
                            CleanupTrayAndTimers();
                            desktop.Shutdown(code);
                        });
                });
            }
            else
            {
                StartInteractive(desktop, provider, initialTheme, openItem, testItem, muteItem, themeItem, exitItem);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void StartInteractive(
        IClassicDesktopStyleApplicationLifetime desktop,
        SimulatedTelemetryProvider provider,
        PocThemeMode initialTheme,
        NativeMenuItem openItem,
        NativeMenuItem testItem,
        NativeMenuItem muteItem,
        NativeMenuItem themeItem,
        NativeMenuItem exitItem)
    {
        if (_trayIcon is null || _iconRenderer is null)
        {
            return;
        }

        PopoverViewModel? viewModel = null;
        viewModel = new PopoverViewModel(
            provider,
            _options.DemoDate,
            initialTheme,
            ApplyThemeVariant,
            () => AvaloniaBenchmarkRunner.UpdateTray(provider.CurrentTelemetry, _trayIcon, _iconRenderer, muteItem));

        _popoverWindow = new PopoverWindow();
        _popoverWindow.AttachViewModel(viewModel);

        void TogglePopover()
        {
            if (_popoverWindow.IsVisible)
            {
                _popoverWindow.Hide();
                return;
            }

            if (_popoverWindow.IsToggleDebounced())
            {
                return;
            }

            _popoverWindow.PositionNearWorkAreaBottomRight();
            _popoverWindow.Show();
            _popoverWindow.Activate();
        }

        _trayIcon.Clicked += (_, _) => TogglePopover();
        openItem.Click += (_, _) =>
        {
            if (!_popoverWindow.IsVisible)
            {
                TogglePopover();
            }
            else
            {
                _popoverWindow.Activate();
            }
        };
        testItem.Click += (_, _) =>
        {
            if (viewModel.CanRunSelfTest)
            {
                viewModel.TriggerSelfTest();
            }
        };
        muteItem.Click += (_, _) => viewModel.ToggleBeeper();
        themeItem.Click += (_, _) => viewModel.ToggleTheme();
        exitItem.Click += (_, _) =>
        {
            CleanupTrayAndTimers();
            desktop.Shutdown(0);
        };

        AvaloniaBenchmarkRunner.UpdateTray(provider.CurrentTelemetry, _trayIcon, _iconRenderer, muteItem);

        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(_options.IntervalMs)
        };
        _pollTimer.Tick += (_, _) =>
        {
            provider.AdvanceTick(TimeSpan.FromMilliseconds(_options.IntervalMs));
            AvaloniaBenchmarkRunner.UpdateTray(provider.CurrentTelemetry, _trayIcon, _iconRenderer, muteItem);
            viewModel.RefreshFromProvider();
        };
        _pollTimer.Start();
    }

    private void ApplyThemeVariant(PocThemeMode mode)
    {
        RequestedThemeVariant = mode == PocThemeMode.Light ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    private void CleanupTrayAndTimers()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pollTimer?.Stop();
        _pollTimer = null;

        if (_popoverWindow is not null)
        {
            _popoverWindow.Close();
            _popoverWindow = null;
        }

        if (_trayIcon is not null)
        {
            _trayIcon.IsVisible = false;
            TrayIcon.SetIcons(this, []);
            _trayIcon.Dispose();
            _trayIcon = null;
        }

        _iconRenderer?.Dispose();
        _iconRenderer = null;
    }
}
