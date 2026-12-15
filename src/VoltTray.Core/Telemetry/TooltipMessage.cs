using System.Globalization;
using VoltTray.Shared;

namespace VoltTray.Core.Telemetry;

/// <summary>
/// UI-agnostic value object representing the structured telemetry payload displayed in a tooltip.
/// Applies the non-redundant tooltip rule: Icon + % (Large) omits percentage and shows DC voltage/runtime;
/// Icon only (Short) includes battery percentage.
/// </summary>
public readonly record struct TooltipMessage(
    string? DeviceLabel,
    double InputVoltageAc,
    double OutputVoltageAc,
    int BatteryPercentage,
    double BatteryVoltageDc = 0.0,
    int? EstimatedRuntimeMinutes = null,
    TrayIconMode IconMode = TrayIconMode.Large,
    string? AvailableUpdateVersion = null)
{

    public static TooltipMessage FromTelemetry(
        UpsTelemetry telemetry,
        TrayIconMode iconMode = TrayIconMode.Large,
        string? availableUpdateVersion = null)
    {
        ArgumentNullException.ThrowIfNull(telemetry);

        return new TooltipMessage(
            telemetry.BankSpec.Label,
            telemetry.InputVoltageAc,
            telemetry.OutputVoltageAc,
            Math.Clamp(telemetry.BatteryPercentage, 0, 100),
            telemetry.BatteryVoltageDc,
            telemetry.EstimatedRuntimeMinutes,
            iconMode,
            availableUpdateVersion);
    }

    public string Format() => Format(IconMode);

    public string Format(TrayIconMode iconMode)
    {
        string metrics;
        if (iconMode == TrayIconMode.Large)
        {
            string runtimeSegment = EstimatedRuntimeMinutes is > 0
                ? string.Create(CultureInfo.InvariantCulture, $" · ≈{EstimatedRuntimeMinutes.Value}m")
                : string.Empty;
            metrics = string.Create(
                CultureInfo.InvariantCulture,
                $"In {InputVoltageAc:F1}V · Out {OutputVoltageAc:F1}V · {BatteryVoltageDc:F2}V{runtimeSegment}");
        }
        else
        {
            metrics = string.Create(
                CultureInfo.InvariantCulture,
                $"In {InputVoltageAc:F1}V · Out {OutputVoltageAc:F1}V · Bat {Math.Clamp(BatteryPercentage, 0, 100)}%");
        }

        string baseText = string.IsNullOrWhiteSpace(DeviceLabel)
            ? metrics
            : $"{DeviceLabel.Trim()} · {metrics}";

        if (string.IsNullOrWhiteSpace(AvailableUpdateVersion))
        {
            return baseText;
        }

        string versionText = AvailableUpdateVersion.Trim().TrimStart('v', 'V');
        string withUpdate = $"{baseText} · Update v{versionText} available";
        return withUpdate.Length <= ApplicationDefaults.MaxTooltipLength
            ? withUpdate
            : withUpdate[..ApplicationDefaults.MaxTooltipLength];
    }
}
