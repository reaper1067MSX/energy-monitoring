using Microsoft.Extensions.DependencyInjection;
using VoltTray.Core.Telemetry;
using VoltTray.UI.Atoms;
using VoltTray.UI.Dialogs;
using VoltTray.UI.Hosting;
using VoltTray.UI.Popover;
using VoltTray.UI.TaskbarPill;
using VoltTray.UI.Themes;
using VoltTray.UI.Tray;

namespace VoltTray.UI.DependencyInjection;

public static class UiServiceCollectionExtensions
{
    public static IServiceCollection AddVoltTrayUi(
        this IServiceCollection services,
        bool enableTaskbarPill,
        bool? showTrayIcon = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IThemeResourceCoordinator, VoltTrayResourceCoordinator>();
        services.AddSingleton<ITransparencyStatusProvider, Win32TransparencyStatusProvider>();
        services.AddSingleton<ISvgIconLibrary, SkiaSvgIconLibrary>();
        services.AddSingleton<ITrayIconRasterizer, TrayIconRasterizer>();
        services.AddSingleton<INativeIconFactory, Win32NativeIconFactory>();
        services.AddSingleton<IPopoverSurfaceRenderer>(sp => new SkiaPopoverSurfaceRenderer(sp.GetRequiredService<ISvgIconLibrary>()));
        services.AddSingleton<IScreenPlacementProvider, Win32ScreenPlacementProvider>();

        services.AddSingleton<ITrayIconView>(sp => new TrayRenderer(
            sp.GetRequiredService<ITrayIconRasterizer>(),
            sp.GetRequiredService<INativeIconFactory>(),
            WindowsThemeDetector.IsLightTaskbar,
            showTrayIcon: showTrayIcon ?? !enableTaskbarPill));
        services.AddSingleton<IPopoverView>(sp => new AvaloniaPopoverView(
            sp.GetRequiredService<IThemeResourceCoordinator>(),
            sp.GetRequiredService<ITransparencyStatusProvider>()));
        services.AddSingleton<IContextMenuView>(_ => new Win32ContextMenu(enableNativeMenu: true));
        services.AddSingleton<IExitDialogView>(sp => new AvaloniaExitDialogView(
            sp.GetRequiredService<IThemeResourceCoordinator>(),
            enableNativeDialog: true));

        if (enableTaskbarPill)
        {
            services.AddSingleton<ITaskbarPillPlacementCalculator, TaskbarPillPlacementCalculator>();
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
                    enableNativeWindow: true),
                sp.GetRequiredService<ITaskbarTooltipProvider>()));
        }

        return services;
    }
}
