using System.Windows.Controls;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.Wpf.Interop;

namespace VoltTray.Poc.Wpf.Services;

internal sealed class TrayIconService : IDisposable
{
    private readonly TrayIconRasterizer _rasterizer = new();
    private readonly TaskbarIcon _taskbarIcon;
    private readonly MenuItem _muteItem;
    private readonly MenuItem _themeItem;
    private bool _disposed;

    public TrayIconService(
        UpsTelemetrySnapshot initialTelemetry,
        Action onTogglePopover,
        Action onSelfTest,
        Action onToggleMute,
        Action onToggleTheme,
        Action onExit)
    {
        ArgumentNullException.ThrowIfNull(initialTelemetry);
        ArgumentNullException.ThrowIfNull(onTogglePopover);
        ArgumentNullException.ThrowIfNull(onSelfTest);
        ArgumentNullException.ThrowIfNull(onToggleMute);
        ArgumentNullException.ThrowIfNull(onToggleTheme);
        ArgumentNullException.ThrowIfNull(onExit);

        var openItem = new MenuItem { Header = "Open VoltTray" };
        openItem.Click += (_, _) => onTogglePopover();

        var testItem = new MenuItem { Header = PocCopyTokens.BatteryTestLabel };
        testItem.Click += (_, _) => onSelfTest();

        _muteItem = new MenuItem { Header = PocCopyTokens.MuteAlarmLabel };
        _muteItem.Click += (_, _) => onToggleMute();

        _themeItem = new MenuItem { Header = "Switch Theme" };
        _themeItem.Click += (_, _) => onToggleTheme();

        var exitItem = new MenuItem { Header = "Exit" };
        exitItem.Click += (_, _) => onExit();

        var menu = new ContextMenu();
        menu.Items.Add(openItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(testItem);
        menu.Items.Add(_muteItem);
        menu.Items.Add(_themeItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(exitItem);

        bool isLightTaskbar = ThemePreferenceReader.IsLightTaskbar();
        _taskbarIcon = new TaskbarIcon
        {
            Id = Guid.NewGuid(),
            Icon = _rasterizer.GetOrRender(initialTelemetry.State, initialTelemetry.BatteryPercentage, isLightTaskbar, 24),
            ToolTipText = PopoverPresentationBuilder.FormatTrayTooltip(initialTelemetry),
            NoLeftClickDelay = true,
            MenuActivation = PopupActivationMode.RightClick,
            ContextMenu = menu
        };

        _taskbarIcon.TrayLeftMouseUp += (_, _) => onTogglePopover();

        try
        {
            _taskbarIcon.ForceCreate(enablesEfficiencyMode: false);
        }
        catch (InvalidOperationException) when (!NativeWin32Placement.HasShellTrayWindow())
        {
            // Headless / non-interactive desktop session without Shell_TrayWnd (matches WinForms/Avalonia resilience).
        }
    }

    public void Update(UpsTelemetrySnapshot telemetry, PocThemeMode appTheme)
    {
        ArgumentNullException.ThrowIfNull(telemetry);
        if (_disposed)
        {
            return;
        }

        bool isLightTaskbar = ThemePreferenceReader.IsLightTaskbar();
        _taskbarIcon.Icon = _rasterizer.GetOrRender(telemetry.State, telemetry.BatteryPercentage, isLightTaskbar, 24);
        _taskbarIcon.ToolTipText = PopoverPresentationBuilder.FormatTrayTooltip(telemetry);
        _muteItem.Header = telemetry.IsBeeperMuted ? PocCopyTokens.UnmuteAlarmLabel : PocCopyTokens.MuteAlarmLabel;
        _themeItem.Header = appTheme == PocThemeMode.Dark ? "Switch to Light Theme" : "Switch to Dark Theme";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _taskbarIcon.Dispose();
        _rasterizer.Dispose();
    }
}
