using Microsoft.Extensions.DependencyInjection;
using VoltTray.Core.Telemetry;
using VoltTray.Poc.Baseline.Adapters;
using VoltTray.Poc.Baseline.Benchmark;
using VoltTray.Poc.Baseline.Interop;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.UI.DependencyInjection;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Models;
using VoltTray.UI.Popover;
using VoltTray.UI.Tokens.Primitives;
using VoltTray.UI.Tray;
using CoreHistorySnapshot = VoltTray.Core.History.TelemetryHistorySnapshot;

namespace VoltTray.Poc.Baseline.Hosting;

internal static class BaselineApplication
{
    public static int Run(string[] args)
    {
        if (!BenchmarkRunnerOptions.TryParse(args, out BenchmarkRunnerOptions options, out string? error))
        {
            Console.Error.WriteLine(error);
            return Win32Constants.ExitCodeFailure;
        }

        var services = new ServiceCollection();
        services.AddVoltTrayUi(enableTaskbarPill: false, showTrayIcon: true);
        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        ITrayIconView trayIcon = serviceProvider.GetRequiredService<ITrayIconView>();
        IPopoverView popover = serviceProvider.GetRequiredService<IPopoverView>();
        IContextMenuView contextMenu = serviceProvider.GetRequiredService<IContextMenuView>();
        IExitDialogView exitDialog = serviceProvider.GetRequiredService<IExitDialogView>();
        IScreenPlacementProvider placementProvider = serviceProvider.GetRequiredService<IScreenPlacementProvider>();

        SimulatedTelemetryProvider provider = SimulatedTelemetryProvider.Create(options.DemoDate);

        return options.Mode switch
        {
            PocRunMode.Standby => BaselineBenchmarkRunner.RunStandbyAsync(options, trayIcon, provider)
                .GetAwaiter()
                .GetResult(),
            PocRunMode.BenchmarkCycles => BaselineBenchmarkRunner.RunBenchmarkCyclesAsync(
                    options,
                    trayIcon,
                    popover,
                    placementProvider,
                    provider)
                .GetAwaiter()
                .GetResult(),
            _ => RunInteractive(options, trayIcon, popover, contextMenu, exitDialog, placementProvider, provider)
        };
    }

    private static int RunInteractive(
        BenchmarkRunnerOptions options,
        ITrayIconView trayIcon,
        IPopoverView popover,
        IContextMenuView contextMenu,
        IExitDialogView exitDialog,
        IScreenPlacementProvider placementProvider,
        SimulatedTelemetryProvider provider)
    {
        UITheme currentTheme = WindowsThemeDetector.GetAppTheme();

        void RefreshViews()
        {
            UpsTelemetrySnapshot snap = provider.CurrentTelemetry;
            UpsTelemetry coreTelemetry = TelemetryBaselineMapper.ToCoreTelemetry(snap);
            trayIcon.UpdateIcon(coreTelemetry.State, coreTelemetry.BatteryPercentage, LayoutTokens.DefaultDpi);
            trayIcon.SetTooltip(PopoverPresentationBuilder.FormatTrayTooltip(snap));

            if (popover.IsVisible)
            {
                (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = PlacementResolver.Resolve(trayIcon, placementProvider);
                CoreHistorySnapshot coreHistory = TelemetryBaselineMapper.ToCoreHistory(provider.CurrentHistory);
                popover.Show(coreTelemetry, currentTheme, anchorRect, edge, workArea, coreHistory);
            }
        }

        void TogglePopover()
        {
            if (popover.IsVisible)
            {
                popover.Hide();
                return;
            }

            (ViewRect anchorRect, ViewRect workArea, TaskbarEdge edge) = PlacementResolver.Resolve(trayIcon, placementProvider);
            UpsTelemetry coreTelemetry = TelemetryBaselineMapper.ToCoreTelemetry(provider.CurrentTelemetry);
            CoreHistorySnapshot coreHistory = TelemetryBaselineMapper.ToCoreHistory(provider.CurrentHistory);
            popover.Show(coreTelemetry, currentTheme, anchorRect, edge, workArea, coreHistory);
        }

        trayIcon.OnTrayIconClicked += TogglePopover;
        popover.OnSelfTestRequested += () =>
        {
            provider.TriggerSelfTest();
            RefreshViews();
        };
        popover.OnToggleBeeperRequested += () =>
        {
            provider.ToggleBeeper();
            RefreshViews();
        };
        trayIcon.OnContextMenuRequested += () =>
        {
            UpsTelemetrySnapshot snap = provider.CurrentTelemetry;
            var menuState = new ContextMenuState(
                IsPaused: false,
                IsBeeperMuted: snap.IsBeeperMuted,
                IsTestInProgress: snap.IsTestInProgress,
                IsDarkTheme: currentTheme == UITheme.Dark,
                IsCompactIconMode: false);

            ContextMenuAction action = contextMenu.Show(menuState, trayIcon.WindowHandle);
            switch (action)
            {
                case ContextMenuAction.Open:
                    if (!popover.IsVisible)
                    {
                        TogglePopover();
                    }
                    break;
                case ContextMenuAction.BatteryTest:
                    provider.TriggerSelfTest();
                    RefreshViews();
                    break;
                case ContextMenuAction.ToggleBeeper:
                    provider.ToggleBeeper();
                    RefreshViews();
                    break;
                case ContextMenuAction.ToggleTheme:
                    currentTheme = currentTheme == UITheme.Dark ? UITheme.Light : UITheme.Dark;
                    if (popover.IsVisible)
                    {
                        RefreshViews();
                    }
                    break;
                case ContextMenuAction.Exit:
                    ExitDialogResult result = exitDialog.Show(currentTheme, trayIcon.WindowHandle);
                    if (result == ExitDialogResult.Close)
                    {
                        popover.Hide();
                        Win32MessagePump.PostQuit(0);
                    }
                    break;
            }
        };

        RefreshViews();
        using var timerWindow = new MessageOnlyTimerWindow(
            options.IntervalMs,
            () =>
            {
                provider.AdvanceTick(TimeSpan.FromMilliseconds(options.IntervalMs));
                RefreshViews();
            });

        return Win32MessagePump.Run();
    }
}
