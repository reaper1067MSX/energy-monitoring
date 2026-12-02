using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.Wpf.Services;
using VoltTray.Poc.Wpf.ViewModels;
using VoltTray.Poc.Wpf.Views;

namespace VoltTray.Poc.Wpf;

public partial class App : Application
{
    private TrayIconService? _trayIcon;
    private PopoverWindow? _popover;
    private PopoverViewModel? _viewModel;
    private DispatcherTimer? _pollingTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

        if (!BenchmarkRunnerOptions.TryParse(e.Args, out BenchmarkRunnerOptions options, out string? error))
        {
            Console.Error.WriteLine(error);
            Shutdown(1);
            return;
        }

        PocThemeMode initialTheme = ThemePreferenceReader.GetAppTheme();
        var themeService = new WpfThemeService();
        themeService.ApplyTheme(initialTheme);

        var provider = SimulatedTelemetryProvider.Create(options.DemoDate);

        if (options.Mode == PocRunMode.Standby)
        {
            _trayIcon = new TrayIconService(
                provider.CurrentTelemetry,
                onTogglePopover: static () => { },
                onSelfTest: () =>
                {
                    provider.TriggerSelfTest();
                    _trayIcon?.Update(provider.CurrentTelemetry, themeService.CurrentMode);
                },
                onToggleMute: () =>
                {
                    provider.ToggleBeeper();
                    _trayIcon?.Update(provider.CurrentTelemetry, themeService.CurrentMode);
                },
                onToggleTheme: () =>
                {
                    PocThemeMode next = themeService.CurrentMode == PocThemeMode.Dark ? PocThemeMode.Light : PocThemeMode.Dark;
                    themeService.ApplyTheme(next);
                    _trayIcon?.Update(provider.CurrentTelemetry, next);
                },
                onExit: () => ShutdownApp(0));

            _ = WpfBenchmarkRunner.RunStandbyAsync(
                options,
                provider,
                _trayIcon,
                themeService,
                () => ShutdownApp(0));
            return;
        }

        if (options.Mode == PocRunMode.BenchmarkCycles)
        {
            _trayIcon = new TrayIconService(
                provider.CurrentTelemetry,
                onTogglePopover: static () => { },
                onSelfTest: static () => { },
                onToggleMute: static () => { },
                onToggleTheme: static () => { },
                onExit: () => ShutdownApp(0));

            _ = WpfBenchmarkRunner.RunBenchmarkCyclesAsync(
                options,
                provider,
                _trayIcon,
                themeService,
                ShutdownApp);
            return;
        }

        _viewModel = new PopoverViewModel(
            provider,
            options.DemoDate,
            initialTheme,
            mode =>
            {
                themeService.ApplyTheme(mode);
                _trayIcon?.Update(provider.CurrentTelemetry, mode);
            });

        _trayIcon = new TrayIconService(
            provider.CurrentTelemetry,
            onTogglePopover: () => TogglePopover(_viewModel),
            onSelfTest: () =>
            {
                provider.TriggerSelfTest();
                _viewModel.RefreshFromProvider();
                _trayIcon?.Update(provider.CurrentTelemetry, themeService.CurrentMode);
            },
            onToggleMute: () =>
            {
                provider.ToggleBeeper();
                _viewModel.RefreshFromProvider();
                _trayIcon?.Update(provider.CurrentTelemetry, themeService.CurrentMode);
            },
            onToggleTheme: () =>
            {
                PocThemeMode next = themeService.CurrentMode == PocThemeMode.Dark ? PocThemeMode.Light : PocThemeMode.Dark;
                themeService.ApplyTheme(next);
                _viewModel.ApplyExternalTheme(next);
                _trayIcon?.Update(provider.CurrentTelemetry, next);
            },
            onExit: () => ShutdownApp(0));

        _trayIcon.Update(provider.CurrentTelemetry, themeService.CurrentMode);

        _pollingTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(options.IntervalMs)
        };
        _pollingTimer.Tick += (_, _) =>
        {
            provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
            _trayIcon?.Update(provider.CurrentTelemetry, themeService.CurrentMode);
            if (_popover?.IsVisible == true)
            {
                _viewModel.RefreshFromProvider();
            }
        };
        _pollingTimer.Start();
    }

    private void TogglePopover(PopoverViewModel viewModel)
    {
        if (_popover is null)
        {
            _popover = new PopoverWindow();
            _popover.AttachViewModel(viewModel);
        }

        if (_popover.IsVisible)
        {
            _popover.Hide();
            return;
        }

        if (_popover.IsToggleDebounced())
        {
            return;
        }

        viewModel.RefreshFromProvider();
        _popover.PositionNearWorkAreaBottomRight();
        _popover.Show();
        _popover.Activate();
    }

    private void ShutdownApp(int exitCode)
    {
        _pollingTimer?.Stop();
        _popover?.Close();
        _trayIcon?.Dispose();
        Shutdown(exitCode);
    }
}
