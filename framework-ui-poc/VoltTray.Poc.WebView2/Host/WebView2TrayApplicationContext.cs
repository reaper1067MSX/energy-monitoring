using System.Globalization;
using System.Windows.Forms;
using VoltTray.Poc.Shared.Benchmark;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Simulation;
using VoltTray.Poc.Shared.Telemetry;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.WebView2.Benchmark;
using VoltTray.Poc.WebView2.Bridge;
using VoltTray.Poc.WebView2.Popover;

namespace VoltTray.Poc.WebView2.Host;

internal sealed class WebView2TrayApplicationContext : ApplicationContext
{
    private const string FrameworkName = "WebView2 (On-Demand)";
    private const int StartupDispatchDelayMs = 30;

    private readonly BenchmarkRunnerOptions _options;
    private readonly SimulatedTelemetryProvider _provider;
    private readonly TrayIconBitmapFactory _iconFactory = new();
    private readonly string _userDataFolder;
    private readonly WebView2PopoverHost _popoverHost;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _openMenuItem;
    private readonly ToolStripMenuItem _muteMenuItem;
    private readonly ToolStripMenuItem _themeMenuItem;
    private readonly System.Windows.Forms.Timer _pollingTimer;
    private System.Windows.Forms.Timer? _startupTimer;
    private System.Windows.Forms.Timer? _standbyTimer;

    private HistoryViewTab _activeTab = HistoryViewTab.FiveDays;
    private PocThemeMode _themeMode;
    private (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) _standbyPreMemory;
    private bool _isTransitioning;
    private bool _disposed;

    public WebView2TrayApplicationContext(BenchmarkRunnerOptions options, SimulatedTelemetryProvider provider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(provider);

        _options = options;
        _provider = provider;
        _themeMode = ThemePreferenceReader.GetAppTheme();
        _userDataFolder = Path.Combine(
            Path.GetTempPath(),
            string.Create(CultureInfo.InvariantCulture, $"VoltTray.Poc.WebView2.{Environment.ProcessId}"));
        _popoverHost = new WebView2PopoverHost(_userDataFolder);

        _openMenuItem = new ToolStripMenuItem("Open VoltTray", null, (_, _) => _ = TogglePopoverAsync());
        var testMenuItem = new ToolStripMenuItem(PocCopyTokens.BatteryTestLabel, null, (_, _) => _ = TriggerSelfTestAsync());
        _muteMenuItem = new ToolStripMenuItem(PocCopyTokens.MuteAlarmLabel, null, (_, _) => _ = ToggleMuteAsync());
        _themeMenuItem = new ToolStripMenuItem("Switch Theme", null, (_, _) => _ = ToggleThemeAsync());
        var exitMenuItem = new ToolStripMenuItem("Exit", null, (_, _) => _ = ShutdownAsync(0));

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.AddRange(
        [
            _openMenuItem,
            new ToolStripSeparator(),
            testMenuItem,
            _muteMenuItem,
            _themeMenuItem,
            new ToolStripSeparator(),
            exitMenuItem
        ]);

        _notifyIcon = new NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
            Visible = true
        };

        if (_options.Mode == PocRunMode.Interactive)
        {
            _notifyIcon.MouseUp += OnNotifyIconMouseUp;
        }

        UpdateTray(_provider.CurrentTelemetry);

        _pollingTimer = new System.Windows.Forms.Timer
        {
            Interval = _options.IntervalMs
        };
        _pollingTimer.Tick += OnPollingTick;

        if (_options.Mode == PocRunMode.BenchmarkCycles)
        {
            // Trigger async work after Application.Run installs WindowsFormsSynchronizationContext (avoids RPC_E_CHANGED_MODE).
            _startupTimer = new System.Windows.Forms.Timer { Interval = StartupDispatchDelayMs };
            _startupTimer.Tick += OnBenchmarkStartupTick;
            _startupTimer.Start();
        }
        else if (_options.Mode == PocRunMode.Standby)
        {
            _standbyPreMemory = BenchmarkCycleMetrics.CaptureMemorySnapshot();
            _pollingTimer.Start();

            if (_options.DurationSeconds > 0)
            {
                _standbyTimer = new System.Windows.Forms.Timer
                {
                    Interval = _options.DurationSeconds * 1000
                };
                _standbyTimer.Tick += OnStandbyDurationTick;
                _standbyTimer.Start();
            }
        }
        else
        {
            _pollingTimer.Start();
        }
    }

    public int ExitCode { get; private set; }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _startupTimer?.Stop();
            _startupTimer?.Dispose();
            _standbyTimer?.Stop();
            _standbyTimer?.Dispose();
            _pollingTimer.Stop();
            _pollingTimer.Dispose();
            _notifyIcon.MouseUp -= OnNotifyIconMouseUp;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _contextMenu.Dispose();
            _popoverHost.Dispose();
            _iconFactory.Dispose();
            CleanupUserDataFolder();
        }

        base.Dispose(disposing);
    }

    private void OnBenchmarkStartupTick(object? sender, EventArgs e)
    {
        _startupTimer?.Stop();
        _startupTimer?.Dispose();
        _startupTimer = null;

        _ = WebView2BenchmarkRunner.RunBenchmarkCyclesAsync(
            _options,
            _provider,
            _popoverHost,
            _themeMode,
            UpdateTray,
            code =>
            {
                ExitCode = code;
                CleanupUserDataFolder();
                ExitThread();
            });
    }

    private void OnStandbyDurationTick(object? sender, EventArgs e)
    {
        _standbyTimer?.Stop();
        _standbyTimer?.Dispose();
        _standbyTimer = null;
        _ = CompleteStandbyAsync();
    }

    private async Task CompleteStandbyAsync()
    {
        try
        {
            _pollingTimer.Stop();
            (long WorkingSetBytes, long PrivateMemoryBytes, long ManagedHeapBytes) postMemory =
                BenchmarkCycleMetrics.CaptureMemorySnapshot();

            BenchmarkResultRecord result = BenchmarkCycleMetrics.BuildResult(
                framework: FrameworkName,
                renderMode: _options.RenderMode,
                runMode: _options.Mode,
                settleSeconds: 0,
                cycles: [],
                preMemory: _standbyPreMemory,
                postMemory: postMemory,
                notes: $"WebView2 on-demand standby completed ({_options.DurationSeconds}s, 0 WebView2 created).");

            await BenchmarkCycleMetrics.WriteResultAsync(result, _options.OutputPath).ConfigureAwait(true);
            await ShutdownAsync(0).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            await ShutdownAsync(1).ConfigureAwait(true);
        }
    }

    private void OnPollingTick(object? sender, EventArgs e)
    {
        UpsTelemetrySnapshot telemetry = _provider.AdvanceTick(TimeSpan.FromMilliseconds(_options.IntervalMs));
        UpdateTray(telemetry);

        if (_popoverHost.IsOpen && !_isTransitioning)
        {
            PopoverLayoutState state = BuildCurrentState();
            _ = _popoverHost.PushStateAsync(state);
        }
    }

    private void OnNotifyIconMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _ = TogglePopoverAsync();
        }
    }

    private async Task TogglePopoverAsync()
    {
        if (_isTransitioning)
        {
            return;
        }

        _isTransitioning = true;
        try
        {
            if (_popoverHost.IsOpen)
            {
                await _popoverHost.CloseAndWaitForProcessExitAsync().ConfigureAwait(true);
            }
            else if (!_popoverHost.IsToggleDebounced())
            {
                PopoverLayoutState state = BuildCurrentState();
                await _popoverHost.OpenAsync(
                    state,
                    HandleClientMessageAsync,
                    onAutoHide: ClosePopoverAsync,
                    suppressAutoHide: false).ConfigureAwait(true);
            }
        }
        finally
        {
            _isTransitioning = false;
        }
    }

    private async Task ClosePopoverAsync()
    {
        if (_isTransitioning || !_popoverHost.IsOpen)
        {
            return;
        }

        _isTransitioning = true;
        try
        {
            await _popoverHost.CloseAndWaitForProcessExitAsync().ConfigureAwait(true);
        }
        finally
        {
            _isTransitioning = false;
        }
    }

    private async Task HandleClientMessageAsync(WebViewClientMessage message)
    {
        switch (message.Type)
        {
            case "tabSwitch":
                _activeTab = message.Value switch
                {
                    "Month" => HistoryViewTab.Month,
                    "OutageDays" => HistoryViewTab.OutageDays,
                    _ => HistoryViewTab.FiveDays
                };
                await PushCurrentStateAsync().ConfigureAwait(true);
                break;

            case "themeToggle":
                await ToggleThemeAsync().ConfigureAwait(true);
                break;

            case "batteryTest":
                await TriggerSelfTestAsync().ConfigureAwait(true);
                break;

            case "muteAlarm":
                await ToggleMuteAsync().ConfigureAwait(true);
                break;

            case "close":
                await ClosePopoverAsync().ConfigureAwait(true);
                break;
        }
    }

    private async Task ToggleThemeAsync()
    {
        _themeMode = _themeMode == PocThemeMode.Dark ? PocThemeMode.Light : PocThemeMode.Dark;
        UpdateTray(_provider.CurrentTelemetry);
        await PushCurrentStateAsync().ConfigureAwait(true);
    }

    private async Task TriggerSelfTestAsync()
    {
        _provider.TriggerSelfTest();
        UpdateTray(_provider.CurrentTelemetry);
        await PushCurrentStateAsync().ConfigureAwait(true);
    }

    private async Task ToggleMuteAsync()
    {
        _provider.ToggleBeeper();
        UpdateTray(_provider.CurrentTelemetry);
        await PushCurrentStateAsync().ConfigureAwait(true);
    }

    private Task PushCurrentStateAsync()
    {
        if (!_popoverHost.IsOpen)
        {
            return Task.CompletedTask;
        }

        return _popoverHost.PushStateAsync(BuildCurrentState());
    }

    private PopoverLayoutState BuildCurrentState() =>
        PopoverPresentationBuilder.Build(
            _provider.CurrentTelemetry,
            _provider.CurrentHistory,
            _activeTab,
            _themeMode,
            _options.DemoDate);

    private void UpdateTray(UpsTelemetrySnapshot telemetry)
    {
        bool isLightTaskbar = ThemePreferenceReader.IsLightTaskbar();
        _notifyIcon.Icon = _iconFactory.GetOrCreateIcon(telemetry.State, telemetry.BatteryPercentage, isLightTaskbar, 24);
        string tooltip = PopoverPresentationBuilder.FormatTrayTooltip(telemetry);
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        _muteMenuItem.Text = telemetry.IsBeeperMuted ? PocCopyTokens.UnmuteAlarmLabel : PocCopyTokens.MuteAlarmLabel;
        _themeMenuItem.Text = _themeMode == PocThemeMode.Dark ? "Switch to Light Theme" : "Switch to Dark Theme";
        _openMenuItem.Text = _popoverHost.IsOpen ? "Hide VoltTray" : "Open VoltTray";
    }

    private async Task ShutdownAsync(int code)
    {
        _pollingTimer.Stop();
        await _popoverHost.CloseAndWaitForProcessExitAsync().ConfigureAwait(true);
        CleanupUserDataFolder();
        ExitCode = code;
        ExitThread();
    }

    private void CleanupUserDataFolder()
    {
        if (!Directory.Exists(_userDataFolder))
        {
            return;
        }

        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Directory.Delete(_userDataFolder, recursive: true);
                return;
            }
            catch
            {
                Thread.Sleep(40);
            }
        }
    }
}
