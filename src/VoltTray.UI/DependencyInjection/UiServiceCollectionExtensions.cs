using Microsoft.Extensions.DependencyInjection;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Atoms;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Hosting;
using VoltTray.UI.Popover;
using VoltTray.UI.Settings;
using VoltTray.UI.TaskbarPill;
using VoltTray.UI.Themes;
using VoltTray.UI.Tray;

namespace VoltTray.UI.DependencyInjection;

public static class UiServiceCollectionExtensions
{
    public static IServiceCollection AddVoltTrayUi(
        this IServiceCollection services,
        bool enableTaskbarPill,
        bool? showTrayIcon = null,
        Func<bool>? anchorNextToClockProvider = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IThemeResourceCoordinator, VoltTrayResourceCoordinator>();
        services.AddSingleton<ITransparencyStatusProvider>(sp => new Win32TransparencyStatusProvider(
            sp.GetService<ITelemetryDiagnosticSink>()));
        services.AddSingleton<ITrayIconRasterizer, TrayIconRasterizer>();
        services.AddSingleton<INativeIconFactory, Win32NativeIconFactory>();
        services.AddSingleton<IScreenPlacementProvider>(sp => new Win32ScreenPlacementProvider(
            sp.GetService<ITelemetryDiagnosticSink>()));

        services.AddSingleton<ITrayIconView>(sp =>
        {
            ITelemetryDiagnosticSink? diagnosticSink = sp.GetService<ITelemetryDiagnosticSink>();
            return new TrayRenderer(
                sp.GetRequiredService<ITrayIconRasterizer>(),
                sp.GetRequiredService<INativeIconFactory>(),
                () => WindowsThemeDetector.IsLightTaskbar(diagnosticSink),
                showTrayIcon: showTrayIcon ?? !enableTaskbarPill,
                diagnosticSink: diagnosticSink);
        });
        services.AddSingleton<ITrayBalloonPort>(sp => (ITrayBalloonPort)sp.GetRequiredService<ITrayIconView>());
        services.AddSingleton<IPopoverView>(sp => new AvaloniaPopoverView(
            sp.GetRequiredService<IThemeResourceCoordinator>(),
            sp.GetRequiredService<ITransparencyStatusProvider>()));
        services.AddSingleton<IContextMenuView>(sp => new AvaloniaContextMenuView(
            sp.GetRequiredService<IThemeResourceCoordinator>(),
            sp.GetRequiredService<IScreenPlacementProvider>(),
            enableNativeMenu: true));
        services.AddSingleton<IExitDialogView>(sp => new AvaloniaExitDialogView(
            sp.GetRequiredService<IThemeResourceCoordinator>(),
            enableNativeDialog: true));
        services.AddSingleton<ICriticalAlertView>(sp => new AvaloniaCriticalAlertView(
            sp.GetRequiredService<IThemeResourceCoordinator>(),
            enableNativeWindow: true));
        services.AddSingleton<IShellLinkLauncher>(sp => new Win32ShellLinkLauncher(
            sp.GetService<ITelemetryDiagnosticSink>()));
        services.AddSingleton<ISettingsView>(sp => new AvaloniaSettingsView(
            sp.GetRequiredService<IThemeResourceCoordinator>(),
            sp.GetRequiredService<IShellLinkLauncher>(),
            enableNativeWindow: true));

        if (enableTaskbarPill)
        {
            services.AddSingleton<ITaskbarPillPlacementCalculator, TaskbarPillPlacementCalculator>();
            services.AddSingleton<ITaskbarElementLocator, UiaTaskbarElementLocator>();
            services.AddSingleton<IShellSpacerBridge, Win32ShellSpacerBridge>();
            services.AddSingleton<ITaskbarPillSurfaceRenderer>(sp => new TaskbarPillSurfaceRenderer(
                sp.GetRequiredService<ITrayIconRasterizer>()));
            services.AddSingleton<IFullscreenStateProvider, Win32FullscreenStateProvider>();
            services.AddSingleton<ITaskbarTooltipProvider, Win32TrackingTooltipProvider>();
            services.AddSingleton<ITooltipContentSink>(sp => sp.GetRequiredService<ITaskbarTooltipProvider>());
            services.AddSingleton<ITaskbarPillView>(sp => new TooltipTaskbarPillDecorator(
                new TaskbarPillWindow(
                    sp.GetRequiredService<ITaskbarPillPlacementCalculator>(),
                    sp.GetRequiredService<ITaskbarPillSurfaceRenderer>(),
                    sp.GetRequiredService<IFullscreenStateProvider>(),
                    WindowsThemeDetector.IsLightTaskbar,
                    enableNativeWindow: true,
                    elementLocator: sp.GetRequiredService<ITaskbarElementLocator>(),
                    anchorNextToClockProvider: anchorNextToClockProvider,
                    shellSpacerBridge: sp.GetRequiredService<IShellSpacerBridge>()),
                sp.GetRequiredService<ITaskbarTooltipProvider>()));
        }

        return services;
    }
}
