using VoltTray.UI.Tray;
using VoltTray.Core.History;
using VoltTray.Core.Telemetry;
using VoltTray.Shared;
using VoltTray.UI.Models;
using VoltTray.UI.Tokens;
using VoltTray.UI.Tokens.Primitives;

namespace VoltTray.UI.Popover;

public class SplitCockpitPresenter
{
    private readonly ITrayIconView _trayIcon;
    private readonly IPopoverView _popover;
    private readonly Func<Task<bool>> _toggleBeeper;
    private readonly Func<Task<bool>> _triggerSelfTest;

    public UpsTelemetry? CurrentTelemetry { get; private set; }

    public SplitCockpitPresenter(
        ITrayIconView trayIcon,
        IPopoverView popover,
        Func<Task<bool>> toggleBeeper,
        Func<Task<bool>> triggerSelfTest)
    {
        _trayIcon = trayIcon ?? throw new ArgumentNullException(nameof(trayIcon));
        _popover = popover ?? throw new ArgumentNullException(nameof(popover));
        _toggleBeeper = toggleBeeper ?? throw new ArgumentNullException(nameof(toggleBeeper));
        _triggerSelfTest = triggerSelfTest ?? throw new ArgumentNullException(nameof(triggerSelfTest));
    }

    public void UpdateTelemetry(UpsTelemetry telemetry, int dpi = LayoutTokens.DefaultDpi, string? modelName = null)
    {
        CurrentTelemetry = telemetry;

        string? resolvedModelName = string.IsNullOrWhiteSpace(modelName)
            ? telemetry.BankSpec.Label
            : modelName;

        _trayIcon.UpdateIcon(telemetry.State, telemetry.BatteryPercentage, dpi);
        _trayIcon.SetTooltip(FormatTooltip(
            telemetry.State,
            telemetry.BatteryPercentage,
            telemetry.EstimatedRuntimeMinutes,
            resolvedModelName));
    }

    public void TogglePopover(
        ViewRect iconRect,
        TaskbarEdge edge,
        ViewRect workArea,
        UITheme theme,
        TelemetryHistorySnapshot? history = null,
        bool isDryRun = false,
        int? pausedMinutesRemaining = null,
        int? criticalShutdownPercentThreshold = null)
    {
        if (_popover.IsVisible)
        {
            _popover.Hide();
        }
        else if (CurrentTelemetry != null)
        {
            _popover.Show(
                CurrentTelemetry,
                theme,
                iconRect,
                edge,
                workArea,
                history,
                isDryRun,
                pausedMinutesRemaining,
                criticalShutdownPercentThreshold);
        }
    }

    public Task<bool> ToggleBeeperAsync() => _toggleBeeper();

    public Task<bool> TriggerSelfTestAsync() => _triggerSelfTest();

    public static (double Cell1, double Cell2) DeriveSymmetricCells(double totalVoltageDc)
    {
        if (totalVoltageDc <= 0.0)
            return (0.0, 0.0);

        double half = Math.Round(totalVoltageDc / 2.0, 2);
        return (half, half);
    }

    public static int CalculateActiveLoadWatts(int loadPercentage, int ratedWatts = 1200)
    {
        int clamped = Math.Clamp(loadPercentage, 0, 100);
        return (int)Math.Round((double)clamped * ratedWatts / 100.0, MidpointRounding.AwayFromZero);
    }

    public static string FormatTooltip(
        UpsOperationalState state,
        int batteryPercentage,
        int? runtimeMinutes,
        string? modelName = null,
        TrayIconMode iconMode = TrayIconMode.Short,
        double? batteryVoltageDc = null)
    {
        string displayTitle = string.IsNullOrWhiteSpace(modelName)
            ? ApplicationDefaults.DefaultUpsDisplayName
            : modelName;
        string? runtimeSegment = RuntimeDisplayFormatter.FormatRuntimeString(runtimeMinutes);
        string metricsSegment;
        if (iconMode == TrayIconMode.Large)
        {
            string dcSegment = batteryVoltageDc is > 0.0
                ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{batteryVoltageDc.Value:F2}V")
                : string.Empty;
            metricsSegment = (dcSegment, runtimeSegment) switch
            {
                ({ Length: > 0 }, not null) => $"{dcSegment} · {runtimeSegment}",
                ({ Length: > 0 }, null) => dcSegment,
                (_, not null) => runtimeSegment,
                _ => string.Empty
            };
        }
        else
        {
            metricsSegment = runtimeSegment is null
                ? $"{batteryPercentage}%"
                : $"{batteryPercentage}% · {runtimeSegment}";
        }

        string suffix = string.IsNullOrEmpty(metricsSegment) ? string.Empty : $" ({metricsSegment})";

        return state switch
        {
            UpsOperationalState.LineNormal => $"{displayTitle} · Online{suffix}",
            UpsOperationalState.OnBattery => $"{displayTitle} · On Battery{suffix}",
            UpsOperationalState.BatteryLow => $"{displayTitle} · Battery Low{suffix}",
            UpsOperationalState.ChargingAvr => $"{displayTitle} · AVR Boost{suffix}",
            UpsOperationalState.Fault => $"{displayTitle} · Fault (Check Unit)",
            UpsOperationalState.Paused => $"{displayTitle} · Monitoring Paused",
            _ => $"{displayTitle} · No Communication"
        };
    }
}
